using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private const string DraftPath = "/api/admin/draft";
    private const string DiscardPath = DraftPath + "/discard";

    private static Task<HttpResponseMessage> SendDraft(OperationScenario scenario, bool discard, Guid? key = null) =>
        discard ? scenario.Client.PostAsJsonAsync(DiscardPath, new
        {
            operationId = key ?? scenario.Id,
            draftId = scenario.DraftId,
            draftVersion = 3
        }) : scenario.Client.PostAsJsonAsync(DraftPath, new { operationId = key ?? scenario.Id });

    private static async Task<JsonElement> DraftBody(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Null(response.Headers.Location);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public void DraftLifecycleDtoKeepsPendingPriceAndExplicitInitialChoice()
    {
        var entry = new ProductEntry(Guid.NewGuid(), "Test", "Description", ProductCategory.MorningDesserts,
            null, [TimeSlot.Afternoon, TimeSlot.Morning]);
        var dto = DraftDto.From(new DraftSnapshot(Guid.NewGuid(), null, null, 8,
            [new(entry, Visibility.Included, StockStatus.SoldOut)], BusinessSchedule.Regular()));
        var product = Assert.Single(dto.Products);
        Assert.Equal(entry.ProductId, product.Id);
        Assert.Null(product.PriceCop);
        Assert.Equal("soldOut", product.InitialAvailability);
        Assert.Equal("morningDesserts", product.Category);
        Assert.Equal(new[] { "morning", "afternoon" }, product.Slots);
    }

    [Fact]
    public async Task DraftLifecycleFirstDraftReplayAndDiscardRespectReceipts()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true);
        using var absent = await scenario.Client.GetAsync(DraftPath);
        await CheckProblem(absent, 404, "not_found");
        using var created = await SendDraft(scenario, false);
        var receipt = await DraftBody(created, HttpStatusCode.Created);
        var draftId = receipt.GetProperty("draftId").GetGuid();
        Assert.NotEqual(Guid.Empty, draftId);
        using var read = await scenario.Client.GetAsync(DraftPath);
        var body = await DraftBody(read);
        Assert.Equal(draftId, body.GetProperty("draftId").GetGuid());
        Assert.Equal(0, body.GetProperty("draftVersion").GetInt64());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("baseRevisionId").ValueKind);
        Assert.Empty(body.GetProperty("products").EnumerateArray());
        Assert.False(body.TryGetProperty("gallery", out _));
        Assert.False(body.TryGetProperty("site", out _));
        var hours = body.GetProperty("schedule");
        Assert.Equal(7, hours.GetProperty("weeklyHours").GetArrayLength());
        Assert.Equal("11:30", hours.GetProperty("middayStarts").GetString());
        Assert.Equal("15:00", hours.GetProperty("afternoonStarts").GetString());
        Assert.Empty(hours.GetProperty("exceptions").EnumerateArray());

        var discard = new { operationId = Guid.NewGuid(), draftId, draftVersion = 0 };
        using var wrong = await scenario.Client.PostAsJsonAsync(DiscardPath, discard with { operationId = scenario.Id });
        await CheckProblem(wrong, 409, "operation_conflict");
        using var stale = await scenario.Client.PostAsJsonAsync(DiscardPath, discard with { draftVersion = 1 });
        await CheckProblem(stale, 409, "draft_conflict");
        using var removed = await scenario.Client.PostAsJsonAsync(DiscardPath, discard);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.True(removed.Headers.CacheControl?.NoStore);
        using var replay = await SendDraft(scenario, false);
        Assert.Equal(receipt.GetRawText(), (await DraftBody(replay, HttpStatusCode.Created)).GetRawText());
        using var missing = await scenario.Client.GetAsync(DraftPath);
        await CheckProblem(missing, 404, "not_found");
        using var next = await SendDraft(scenario, false, Guid.NewGuid());
        var nextId = (await DraftBody(next, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        Assert.NotEqual(draftId, nextId);
        using var duplicate = await scenario.Client.PostAsJsonAsync(DiscardPath, discard);
        Assert.Equal(HttpStatusCode.NoContent, duplicate.StatusCode);
        Assert.Empty(await duplicate.Content.ReadAsByteArrayAsync());
        using var changed = await scenario.Client.PostAsJsonAsync(DiscardPath, discard with { draftId = nextId });
        await CheckProblem(changed, 409, "operation_conflict");
        using var old = await scenario.Client.PostAsJsonAsync(DiscardPath, discard with { operationId = Guid.NewGuid() });
        await CheckProblem(old, 409, "draft_conflict");
        using var recovery = await scenario.Client.GetAsync(scenario.Path);
        var recovered = await DraftBody(recovery);
        Assert.Equal(receipt.GetRawText(), recovered.GetProperty("result").GetRawText());
        using var unknown = await scenario.Client.GetAsync($"/api/admin/operations/{Guid.NewGuid()}");
        await CheckProblem(unknown, 404, "not_found");
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.Equal(nextId, (await db.Set<SiteState>().SingleAsync()).DraftRevisionId);
        Assert.Equal(3, await db.Set<Operation>().CountAsync());
        Assert.Equal(1, await db.Set<Revision>().CountAsync());
    }

    [Fact]
    public async Task DraftLifecycleCloneKeepsOrderReferencesAndCustomSchedule()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await MenuData.Seed(db);
        var state = await db.Set<SiteState>().SingleAsync();
        var previous = state.PublishedRevisionId;
        var original = state.DraftRevisionId;
        using var discard = await scenario.Client.PostAsJsonAsync(DiscardPath,
            new { operationId = Guid.NewGuid(), draftId = original, draftVersion = 3 });
        Assert.Equal(HttpStatusCode.NoContent, discard.StatusCode);
        db.ChangeTracker.Clear();
        state = await db.Set<SiteState>().SingleAsync();
        state.PublishedRevisionId = await MenuData.AddVersion(db, "B");
        await db.SaveChangesAsync();
        var source = state.PublishedRevisionId;
        using var created = await SendDraft(scenario, false);
        var receipt = await DraftBody(created, HttpStatusCode.Created);
        Assert.Equal(source, receipt.GetProperty("baseRevisionId").GetGuid());
        using var read = await scenario.Client.GetAsync(DraftPath);
        var body = await DraftBody(read);
        Assert.Equal(0, body.GetProperty("draftVersion").GetInt64());
        Assert.Equal(source, body.GetProperty("baseRevisionId").GetGuid());
        var items = body.GetProperty("products").EnumerateArray().ToArray();
        var ids = await db.Set<ProductEntryRow>().AsNoTracking().Where(e => e.RevisionId == source)
            .OrderBy(e => e.Position).ThenBy(e => e.ProductId).Select(e => e.ProductId).ToArrayAsync();
        Assert.Equal(ids, items.Select(i => i.GetProperty("id").GetGuid()));
        var first = items.Single(i => i.GetProperty("id").GetGuid() == MenuData.First);
        Assert.Equal("B", first.GetProperty("name").GetString());
        Assert.Equal(0, first.GetProperty("priceCop").GetInt32());
        Assert.Equal(MenuData.PhotoId, first.GetProperty("photoId").GetGuid());
        Assert.Equal("Test", first.GetProperty("alt").GetString());
        Assert.False(first.GetProperty("vegan").GetBoolean());
        Assert.Contains(items, i => i.GetProperty("visibility").GetString() == "retired");
        Assert.DoesNotContain("availability", body.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret-key", body.GetRawText());
        var exception = Assert.Single(body.GetProperty("schedule").GetProperty("exceptions").EnumerateArray());
        Assert.Equal("2026-12-15", exception.GetProperty("localDate").GetString());
        Assert.True(exception.GetProperty("closed").GetBoolean());
        Assert.False(exception.TryGetProperty("opens", out _));
        db.ChangeTracker.Clear();
        var after = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(source, after.PublishedRevisionId);
        Assert.Equal(7, after.Sequence);
        Assert.Equal(receipt.GetProperty("draftId").GetGuid(), after.DraftRevisionId);
        Assert.False(await db.Set<Revision>().AnyAsync(r => r.Id == original));
        Assert.True(await db.Set<Revision>().AnyAsync(r => r.Id == previous && r.PublishedAtUtc != null));
        Assert.Equal(3, await db.Set<Revision>().CountAsync(r => r.PublishedAtUtc != null));
        Assert.Equal(3, await db.Set<Product>().CountAsync());
        Assert.Equal(1, await db.Set<Photo>().CountAsync());
        Assert.Equal(3, await db.Set<Stock>().CountAsync());
        var stock = await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First);
        Assert.Equal(StockStatus.SoldOut, stock.Status);
        Assert.Equal(0, stock.StockVersion);
        Assert.Equal(2, await db.Set<Operation>().CountAsync());
    }

    [Fact]
    public async Task DraftLifecycleReadRemainsConsistentAcrossDiscard()
    {
        using var certificate = LoopbackCertificate();
        var barrier = new MenuBarrier();
        await using var app = await StartAuthentication(certificate, interceptor: barrier);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await MenuData.Seed(db);
        var draftId = (await db.Set<SiteState>().SingleAsync()).DraftRevisionId;
        using var reader = HttpsClient(app, certificate, new());
        using var writer = HttpsClient(app, certificate, new());
        await LoginAsEditor(reader);
        await LoginAsEditor(writer);
        writer.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(writer));
        barrier.PauseBefore = "FROM \"ProductSlots\"";
        var pending = reader.GetAsync(DraftPath);
        try
        {
            await barrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var response = await writer.PostAsJsonAsync(DiscardPath,
                new { operationId = Guid.NewGuid(), draftId, draftVersion = 3 });
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
        finally { barrier.Resume.TrySetResult(); }
        using var read = await pending;
        var body = await DraftBody(read);
        Assert.Equal(draftId, body.GetProperty("draftId").GetGuid());
        Assert.Equal(3, body.GetProperty("products").GetArrayLength());
        Assert.Equal(7, body.GetProperty("schedule").GetProperty("weeklyHours").GetArrayLength());
        using var later = await reader.GetAsync(DraftPath);
        await CheckProblem(later, 404, "not_found");
        Assert.Equal(1, await db.Set<Operation>().CountAsync());
    }

    [Fact]
    public async Task DraftLifecycleTwoEditorsCreateOnlyOneDraft()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true);
        using var second = scenario.NewClient();
        await LoginAsEditor(second);
        second.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(second));
        scenario.Probe.BeforeCommit = async () =>
        {
            scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(15));
        };
        var first = SendDraft(scenario, false);
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var competing = second.PostAsJsonAsync(DraftPath, new { operationId = Guid.NewGuid() });
        try
        {
            await scenario.WaitForSecondWriter();
            Assert.False(competing.IsCompleted);
        }
        finally { scenario.Release.TrySetResult(); }
        using var winner = await first;
        Assert.Equal(HttpStatusCode.Created, winner.StatusCode);
        using var loser = await competing;
        await CheckProblem(loser, 409, "draft_conflict");
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.Equal(1, await db.Set<Operation>().CountAsync());
        Assert.Equal(1, await db.Set<Revision>().CountAsync());
    }

    [Fact]
    public async Task DraftLifecycleRejectsAmbiguousOrDeferredInput()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true);
        var key = $"\"operationId\":\"{scenario.Id}\"";
        foreach (var json in new[] { "{}", "{", "null", $"{{{key},{key}}}", $"{{{key},\"sourceRevisionId\":null}}" })
        {
            using var response = await scenario.Client.PostAsync(DraftPath, new StringContent(json, Encoding.UTF8, "application/json"));
            await CheckProblem(response, 400, "invalid_request");
        }
        using var missing = await scenario.Client.PostAsJsonAsync(DiscardPath, new { operationId = scenario.Id, draftId = Guid.NewGuid() });
        await CheckProblem(missing, 400, "invalid_request");
        await scenario.AssertRows(0, 0);
    }
}
