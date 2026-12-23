using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private const string PreviewPath = DraftPath + "/preview";

    private static async Task<JsonElement> Preview(HttpClient client)
    {
        using var response = await client.GetAsync(PreviewPath);
        var result = await DraftBody(response);
        Assert.Equal(6, result.EnumerateObject().Count());
        return result;
    }

    [Fact]
    public async Task DraftPreviewFirstReviewAllowsEmptyAndIncompleteDrafts()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true);
        using var absent = await scenario.Client.GetAsync(PreviewPath);
        await CheckProblem(absent, 404, "not_found");
        using var created = await SendDraft(scenario, false);
        var id = (await DraftBody(created, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        var empty = await Preview(scenario.Client);
        Assert.Equal(id, empty.GetProperty("draftId").GetGuid());
        Assert.Equal(0, empty.GetProperty("draftVersion").GetInt64());
        Assert.Equal(JsonValueKind.Null, empty.GetProperty("baseRevisionId").ValueKind);
        Assert.Empty(empty.GetProperty("products").EnumerateArray());
        var hours = Assert.Single(empty.GetProperty("changes").EnumerateArray());
        Assert.Equal("schedule", hours.GetProperty("path").GetString());
        Assert.Equal(JsonValueKind.Null, hours.GetProperty("oldValue").ValueKind);
        Assert.Equal(empty.GetProperty("schedule").GetRawText(), hours.GetProperty("newValue").GetRawText());

        var add = EditBody(scenario, AddProduct, 0, Guid.NewGuid());
        add["draftId"] = id;
        using var saved = await SendEdit(scenario.Client, AddProduct, add);
        var productId = (await DraftBody(saved, HttpStatusCode.Created)).GetProperty("productId").GetGuid();
        var draft = await Preview(scenario.Client);
        Assert.Equal(1, draft.GetProperty("draftVersion").GetInt64());
        var change = draft.GetProperty("changes")[0];
        Assert.Equal($"products[{productId}]", change.GetProperty("path").GetString());
        Assert.Equal(JsonValueKind.Null, change.GetProperty("oldValue").ValueKind);
        var added = change.GetProperty("newValue");
        Assert.Equal(JsonValueKind.Null, added.GetProperty("priceCop").ValueKind);
        Assert.Equal("soldOut", added.GetProperty("initialAvailability").GetString());
        Assert.False(added.TryGetProperty("availability", out _));
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.Empty(await db.Set<Stock>().ToListAsync());
        Assert.Null((await db.Set<SiteState>().SingleAsync()).PublishedRevisionId);
        Assert.Equal(2, await db.Set<Operation>().CountAsync());
    }

    [Fact]
    public async Task DraftPreviewUnchangedCloneIgnoresStockAndDoesNotWrite()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var discarded = await SendDraft(scenario, true);
        Assert.Equal(HttpStatusCode.NoContent, discarded.StatusCode);
        using var copy = await SendDraft(scenario, false, Guid.NewGuid());
        var id = (await DraftBody(copy, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        var first = await Preview(scenario.Client);
        Assert.Empty(first.GetProperty("changes").EnumerateArray());
        Assert.Equal(scenario.RevisionId, first.GetProperty("baseRevisionId").GetGuid());
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await db.Database.OpenConnectionAsync();
        var stock = await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First);
        stock.Change(StockStatus.Available, 0);
        await db.SaveChangesAsync();
        await using var observer = db.Database.GetDbConnection().CreateCommand();
        observer.CommandText = "PRAGMA data_version";
        var before = await observer.ExecuteScalarAsync();
        Assert.NotNull(before);
        var after = await Preview(scenario.Client);
        Assert.Equal(first.GetRawText(), after.GetRawText());
        Assert.Equal(before, await observer.ExecuteScalarAsync());
        Assert.DoesNotContain("availability", after.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret-key", after.GetRawText());
        db.ChangeTracker.Clear();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(id, state.DraftRevisionId);
        Assert.Equal(scenario.RevisionId, state.PublishedRevisionId);
        Assert.Equal(7, state.Sequence);
        Assert.Equal(0, (await db.Set<Revision>().SingleAsync(r => r.Id == id)).DraftVersion);
        Assert.Equal(2, await db.Set<Operation>().CountAsync());
        Assert.Equal(1, (await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First)).StockVersion);
    }

    [Fact]
    public async Task DraftPreviewUsesTheReviewedBaseAndReportsFieldsInStableOrder()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var product = EditBody(scenario, ReplaceProduct);
        using var edited = await SendEdit(scenario.Client, ReplaceProduct, product);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var hours = EditBody(scenario, ReplaceSchedule, 4, Guid.NewGuid());
        hours["weeklyHours"]![2]!["opens"] = "08:30";
        using var updated = await SendEdit(scenario.Client, ReplaceSchedule, hours);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        var preview = await Preview(scenario.Client);
        Assert.Equal(preview.GetRawText(), (await Preview(scenario.Client)).GetRawText());
        Assert.Equal(scenario.DraftId, preview.GetProperty("draftId").GetGuid());
        Assert.Equal(scenario.RevisionId, preview.GetProperty("baseRevisionId").GetGuid());
        Assert.Equal(5, preview.GetProperty("draftVersion").GetInt64());
        var changes = preview.GetProperty("changes").EnumerateArray().ToDictionary(c => c.GetProperty("path").GetString()!);
        var path = $"products[{MenuData.First}]";
        Assert.Equal("A", changes[path + ".name"].GetProperty("oldValue").GetString());
        Assert.Equal("Editado", changes[path + ".name"].GetProperty("newValue").GetString());
        Assert.Equal(0, changes[path + ".priceCop"].GetProperty("oldValue").GetInt32());
        Assert.Equal(JsonValueKind.Null, changes[path + ".priceCop"].GetProperty("newValue").ValueKind);
        Assert.Equal(MenuData.PhotoId, changes[path + ".photoId"].GetProperty("oldValue").GetGuid());
        Assert.False(changes[path + ".vegan"].GetProperty("oldValue").GetBoolean());
        Assert.Equal(JsonValueKind.Null, changes[path + ".vegan"].GetProperty("newValue").ValueKind);
        Assert.Equal("afternoon", changes[path + ".slots"].GetProperty("newValue")[1].GetString());
        Assert.Equal("08:30", changes["schedule.weeklyHours[2].opens"].GetProperty("newValue").GetString());
        Assert.Equal("11:30", changes["schedule.middayStarts"].GetProperty("oldValue").GetString());
        Assert.Equal("16:00", changes["schedule.afternoonStarts"].GetProperty("newValue").GetString());
        Assert.True(changes["schedule.exceptions[2026-12-25]"].GetProperty("newValue").GetProperty("closed").GetBoolean());
        var draft = await ReadEditedDraft(scenario);
        Assert.False(draft.TryGetProperty("changes", out _));
        foreach (var field in draft.EnumerateObject())
            Assert.Equal(field.Value.GetRawText(), preview.GetProperty(field.Name).GetRawText());
    }

    [Fact]
    public async Task DraftPreviewConcurrentEditReturnsOneCompleteVersion()
    {
        using var certificate = LoopbackCertificate();
        var barrier = new MenuBarrier();
        await using var app = await StartAuthentication(certificate, interceptor: barrier);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await MenuData.Seed(db);
        var state = await db.Set<SiteState>().SingleAsync();
        await db.Set<Revision>().Where(r => r.Id == state.DraftRevisionId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.BaseRevisionId, state.PublishedRevisionId));
        using var reader = HttpsClient(app, certificate, new());
        using var writer = HttpsClient(app, certificate, new());
        await LoginAsEditor(reader);
        await LoginAsEditor(writer);
        writer.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(writer));
        var first = await Preview(reader);
        barrier.PauseBefore = "FROM \"ProductSlots\"";
        var pending = Preview(reader);
        try
        {
            await barrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var response = await writer.PutAsJsonAsync($"{DraftPath}/products/{MenuData.First}", new
            {
                operationId = Guid.NewGuid(),
                draftId = state.DraftRevisionId,
                draftVersion = 3,
                product = new { name = "Nuevo", category = "drinks", description = "Desc", priceCop = 9, slots = new[] { "morning" } }
            });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        finally { barrier.Resume.TrySetResult(); }
        Assert.Equal(first.GetRawText(), (await pending).GetRawText());
        var next = await Preview(reader);
        Assert.Equal(4, next.GetProperty("draftVersion").GetInt64());
        var name = next.GetProperty("changes").EnumerateArray().Single(c =>
            c.GetProperty("path").GetString() == $"products[{MenuData.First}].name");
        Assert.Equal("A", name.GetProperty("oldValue").GetString());
        Assert.Equal("Nuevo", name.GetProperty("newValue").GetString());
    }

    [Theory]
    [InlineData("session")]
    [InlineData("permission")]
    [InlineData("inactive")]
    [InlineData("stamp")]
    public async Task DraftPreviewRequiresCurrentSessionAndEdit(string method)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var anonymous = scenario.NewClient();
        using var unauthenticated = await anonymous.GetAsync(PreviewPath);
        await CheckProblem(unauthenticated, 401, "unauthenticated");
        await Preview(scenario.Client);
        await RevokeOperationAccess(scenario, method, "edit");
        using var revoked = await scenario.Client.GetAsync(PreviewPath);
        await CheckProblem(revoked, 401, "unauthenticated");
        Assert.DoesNotContain("Private", await revoked.Content.ReadAsStringAsync());
        if (method == "permission")
        {
            using var fresh = scenario.NewClient();
            await LoginAsEditor(fresh);
            using var denied = await fresh.GetAsync(PreviewPath);
            await CheckProblem(denied, 403, "forbidden");
        }
    }
}
