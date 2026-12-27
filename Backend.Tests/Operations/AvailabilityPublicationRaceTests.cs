using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static async Task<JsonElement> PublicStock(HttpClient visitor)
    {
        using var response = await visitor.GetAsync("/api/menu");
        return await DraftBody(response);
    }

    private static void CheckPublicStock(JsonElement admin, JsonElement menu, Guid revision, long sequence)
    {
        foreach (var view in new[] { admin, menu })
        {
            Assert.Equal(revision, view.GetProperty("revisionId").GetGuid());
            Assert.Equal(sequence, view.GetProperty("sequence").GetInt64());
        }
        var products = menu.GetProperty("products").EnumerateArray().ToDictionary(p => p.GetProperty("id").GetGuid());
        var items = admin.GetProperty("items");
        Assert.Equal(items.GetArrayLength(), products.Count);
        foreach (var item in items.EnumerateArray())
        {
            var product = products[item.GetProperty("productId").GetGuid()];
            foreach (var field in new[] { "name", "availability" })
                Assert.Equal(item.GetProperty(field).GetString(), product.GetProperty(field).GetString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AvailabilityRacePublicationRetiresAndReincludes(bool undo, bool publishFirst)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        using var visitor = scenario.NewClient();
        using var publisher = scenario.NewClient();
        await LoginAsEditor(publisher);
        publisher.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(publisher));
        var input = SingleBatch(scenario);
        JsonElement? seed = undo ? await ConfirmBatch(client, input, 8) : null;
        var compensation = new AvailabilityUndoInput(Guid.NewGuid(), scenario.RevisionId);
        var key = undo ? compensation.OperationId : input.OperationId;
        await SetVisibility(publisher, MenuData.First, Retirement(scenario) with { OperationId = Guid.NewGuid() });
        var reviewed = ReviewedPublication(Guid.NewGuid(), await Preview(publisher));
        Task<HttpResponseMessage> Publish() => publisher.PostAsJsonAsync(Publications, reviewed);
        Task<HttpResponseMessage> Write() => undo
            ? client.PostAsJsonAsync(UndoPath(seed!.Value), compensation)
            : client.PostAsJsonAsync(BatchesPath, input);

        var (first, second) = await RunStockRace(scenario, publishFirst ? Publish : Write, publishFirst ? Write : Publish,
            publishFirst ? "revision_conflict" : null);
        var count = (undo ? 1 : 0) + (publishFirst ? 0 : 1);
        var sequence = 8 + count;
        var publication = publishFirst ? first : second!.Value;
        Assert.Equal(scenario.DraftId, publication.GetProperty("revisionId").GetGuid());
        Assert.Equal(sequence, publication.GetProperty("sequence").GetInt64());
        await CheckStockLookup(publisher, reviewed.OperationId, publication);
        await CheckStockAudit(scenario, sequence, count, count, scenario.DraftId);
        var retired = await ReadAvailability(client);
        CheckPublicStock(retired, await PublicStock(visitor), scenario.DraftId, sequence);
        Assert.Equal(MenuData.Second, Assert.Single(retired.GetProperty("items").EnumerateArray()).GetProperty("productId").GetGuid());

        using var clone = await SendDraft(scenario, false, Guid.NewGuid());
        var draftId = (await DraftBody(clone, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        await SetVisibility(publisher, MenuData.First, new(Guid.NewGuid(), draftId, 0, "included"));
        var next = ReviewedPublication(Guid.NewGuid(), await Preview(publisher));
        using var included = await publisher.PostAsJsonAsync(Publications, next);
        Assert.Equal(HttpStatusCode.Created, included.StatusCode);
        var current = await ReadAvailability(client);
        CheckPublicStock(current, await PublicStock(visitor), draftId, sequence + 1);
        var restored = current.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("productId").GetGuid() == MenuData.First);
        Assert.Equal(count, restored.GetProperty("stockVersion").GetInt64());
        Assert.Equal(count == 1 ? "available" : "soldOut", restored.GetProperty("availability").GetString());
        Assert.Equal("Private", restored.GetProperty("name").GetString());
        await CheckStockLookup(client, key, publishFirst ? null : first);
        if (seed.HasValue) await CheckBatchReceipt(client, input, seed.Value);
        await CheckStockAudit(scenario, sequence + 1, count, count, draftId);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var entries = await db.Set<ProductEntryRow>().Where(p => p.ProductId == MenuData.First).ToArrayAsync();
        Assert.Equal(4, entries.Length);
        Assert.All(entries, e => Assert.Equal(MenuData.PhotoId, e.PhotoId));
        Assert.Equal(scenario.DraftId, Assert.Single(entries, e => e.Visibility == Visibility.Retired).RevisionId);
        Assert.Equal(4, (await db.Set<Revision>().SingleAsync(r => r.Id == scenario.DraftId)).DraftVersion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AvailabilityRaceReadersKeepCompleteSnapshotDuringBatch(bool undo)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        using var visitor = scenario.NewClient();
        var input = await PrepareStock(scenario, true, true);
        var path = undo ? UndoPath(await ConfirmBatch(client, input, 9)) : null;
        var draft = await ReadEditedDraft(scenario);
        var preview = await Preview(client);
        var prior = await ReadAvailability(client);
        var menu = await PublicStock(visitor);
        var adminBarrier = new MenuBarrier { PauseBefore = "FROM \"ProductSlots\"" };
        var publicBarrier = new MenuBarrier { PauseBefore = "FROM \"ProductSlots\"" };
        scenario.Probe.ReadBarrier = adminBarrier;
        var adminRead = ReadAvailability(client);
        Task<JsonElement> publicRead;
        var key = undo ? Guid.NewGuid() : input.OperationId;
        JsonElement result;
        try
        {
            await adminBarrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            scenario.Probe.ReadBarrier = publicBarrier;
            publicRead = PublicStock(visitor);
            await publicBarrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            result = undo ? await ConfirmUndo(client, path!, new(key, scenario.RevisionId)) : await ConfirmBatch(client, input, 9);
            Assert.False(adminRead.IsCompleted);
            Assert.False(publicRead.IsCompleted);
        }
        finally
        {
            adminBarrier.Resume.TrySetResult();
            publicBarrier.Resume.TrySetResult();
        }
        var oldAdmin = await adminRead;
        var oldMenu = await publicRead;
        Assert.Equal(prior.GetRawText(), oldAdmin.GetRawText());
        Assert.Equal(menu.GetProperty("products").GetRawText(), oldMenu.GetProperty("products").GetRawText());
        CheckPublicStock(oldAdmin, oldMenu, scenario.RevisionId, undo ? 9 : 8);
        var after = await ReadAvailability(client);
        CheckPublicStock(after, await PublicStock(visitor), scenario.RevisionId, undo ? 10 : 9);
        var items = after.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.All(items.EnumerateArray(), i => Assert.Equal(undo ? "available" : "soldOut", i.GetProperty("availability").GetString()));
        Assert.Equal(undo ? 3 : 2, items[0].GetProperty("stockVersion").GetInt64());
        Assert.Equal(undo ? 2 : 1, items[1].GetProperty("stockVersion").GetInt64());
        Assert.Equal(draft.GetRawText(), (await ReadEditedDraft(scenario)).GetRawText());
        Assert.Equal(preview.GetRawText(), (await Preview(client)).GetRawText());
        await CheckStockLookup(client, key, result);
        await CheckStockAudit(scenario, undo ? 10 : 9, undo ? 3 : 2, undo ? 5 : 3);
    }
}
