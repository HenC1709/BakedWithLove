using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static async Task<Guid> PublishRetirementAndLaterProduct(OperationScenario scenario)
    {
        var client = scenario.Client;
        await SetVisibility(client, MenuData.First, Retirement(scenario) with { OperationId = Guid.NewGuid() });
        var add = EditBody(scenario, AddProduct, 4, Guid.NewGuid());
        add["product"]!["priceCop"] = 900;
        add["initialAvailability"] = "available";
        using var created = await SendEdit(client, AddProduct, add);
        var later = (await DraftBody(created, HttpStatusCode.Created)).GetProperty("productId").GetGuid();
        var review = ReviewedPublication(Guid.NewGuid(), await Preview(client));
        using var published = await client.PostAsJsonAsync(Publications, review);
        Assert.Equal(HttpStatusCode.Created, published.StatusCode);
        return later;
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public async Task RestoreRaceStockAndCompensation(bool publishing, bool undo, bool editorialFirst)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        using var other = await RestoreDevice(scenario);
        using var visitor = scenario.NewClient();
        var initial = SingleBatch(scenario) with { OperationId = Guid.NewGuid() };
        var first = await ConfirmBatch(client, initial, 8);
        var later = await PublishRetirementAndLaterProduct(scenario);
        var source = scenario.RevisionId;
        var current = scenario.DraftId;
        var batch = new AvailabilityBatchInput(Guid.NewGuid(), current, "soldOut", [new(MenuData.Second, 0), new(later, 0)]);
        JsonElement? original = undo ? await ConfirmBatch(other, batch, 10) : null;
        var reversal = new AvailabilityUndoInput(Guid.NewGuid(), current);
        JsonElement? restored = publishing ? await ConfirmRestore(scenario, source, current) : null;
        var review = publishing ? ReviewedPublication(Guid.NewGuid(), await Preview(client)) : null;
        Task<HttpResponseMessage> Editorial() => publishing
            ? client.PostAsJsonAsync(Publications, review)
            : RestoreDraft(client, scenario.Id, source);
        Task<HttpResponseMessage> Operational() => undo
            ? other.PostAsJsonAsync(UndoPath(original!.Value), reversal)
            : other.PostAsJsonAsync(BatchesPath, batch);

        var pair = await OrderRestoreRequests(scenario, editorialFirst, Editorial, Operational);
        using var editorial = pair.Left;
        using var operational = pair.Right;
        var result = await DraftBody(editorial, HttpStatusCode.Created);
        var accepted = !publishing || !editorialFirst;
        var operationId = undo ? reversal.OperationId : batch.OperationId;
        JsonElement? effect = null;
        if (accepted)
        {
            effect = await DraftBody(operational, HttpStatusCode.Created);
            Assert.Equal(undo ? 11 : 10, effect.Value.GetProperty("sequence").GetInt64());
            Assert.Equal(current, effect.Value.GetProperty("revisionId").GetGuid());
            Assert.Equal(2, effect.Value.GetProperty("items").GetArrayLength());
        }
        else await CheckProblem(operational, 409, "revision_conflict");
        await CheckStockLookup(other, operationId, effect);
        var version = (undo ? 1 : 0) + (accepted ? 1 : 0);
        var sequence = 9 + version;
        if (!publishing)
        {
            restored = result;
            var snapshot = await ReadAvailability(client);
            CheckPublicStock(snapshot, await PublicStock(visitor), current, sequence);
            Assert.Equal(2, snapshot.GetProperty("items").GetArrayLength());
            Assert.All(snapshot.GetProperty("items").EnumerateArray(), p => Assert.Equal(version, p.GetProperty("stockVersion").GetInt64()));
            review = ReviewedPublication(Guid.NewGuid(), await Preview(client));
            using var published = await client.PostAsJsonAsync(Publications, review);
            result = await DraftBody(published, HttpStatusCode.Created);
        }

        var id = restored!.Value.GetProperty("draftId").GetGuid();
        Assert.Equal(current, restored.Value.GetProperty("baseRevisionId").GetGuid());
        Assert.Equal(id, result.GetProperty("revisionId").GetGuid());
        Assert.Equal(sequence + 1, result.GetProperty("sequence").GetInt64());
        await CheckRestoreReceipt(scenario, source, restored.Value);
        await CheckPublicationReceipt(client, review!, result.GetRawText());
        var admin = await ReadAvailability(client);
        CheckPublicStock(admin, await PublicStock(visitor), id, sequence + 1);
        var items = admin.GetProperty("items").EnumerateArray().ToDictionary(p => p.GetProperty("productId").GetGuid());
        Assert.Equal(2, items.Count);
        Assert.Equal("available", items[MenuData.First].GetProperty("availability").GetString());
        Assert.Equal(1, items[MenuData.First].GetProperty("stockVersion").GetInt64());
        Assert.Equal(version, items[MenuData.Second].GetProperty("stockVersion").GetInt64());
        Assert.Equal(version == 1 ? "soldOut" : "available", items[MenuData.Second].GetProperty("availability").GetString());

        var stale = batch with { OperationId = Guid.NewGuid(), RevisionId = id };
        using var conflict = await other.PostAsJsonAsync(BatchesPath, stale);
        await CheckProblem(conflict, 409, "stock_conflict");
        var problem = await conflict.Content.ReadFromJsonAsync<JsonElement>();
        var conflicts = problem.GetProperty("conflictingProductIds").EnumerateArray().Select(p => p.GetGuid()).ToArray();
        Assert.Contains(later, conflicts);
        Assert.Equal(version != 0, conflicts.Contains(MenuData.Second));
        await CheckStockLookup(other, stale.OperationId, null);
        Assert.Equal(admin.GetRawText(), (await ReadAvailability(client)).GetRawText());

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await CheckBatchHistory(db, initial, first);
        if (original != null) await CheckBatchHistory(db, batch, original.Value);
        else if (accepted) await CheckBatchHistory(db, batch, effect!.Value);
        Assert.Equal(version + 1, await db.Set<StockBatch>().CountAsync());
        Assert.Equal(1 + 2 * version, await db.Set<StockChange>().CountAsync());
        Assert.Equal(4, await db.Set<Product>().CountAsync());
        Assert.True(await db.Set<Product>().AnyAsync(p => p.Id == later));
        Assert.Equal(current, (await db.Set<ProductEntryRow>().SingleAsync(e => e.ProductId == later)).RevisionId);
        var stocks = await db.Set<Stock>().ToDictionaryAsync(s => s.ProductId);
        Assert.Equal(4, stocks.Count);
        foreach (var product in new[] { later, MenuData.Second })
        {
            Assert.Equal(version, stocks[product].StockVersion);
            Assert.Equal(version == 1 ? StockStatus.SoldOut : StockStatus.Available, stocks[product].Status);
        }
        if (undo && accepted)
        {
            var inverse = await db.Set<StockBatch>().SingleAsync(b => b.ReversesBatchId != null);
            Assert.Equal(original!.Value.GetProperty("batchId").GetGuid(), inverse.ReversesBatchId);
            Assert.Equal(effect!.Value.GetProperty("batchId").GetGuid(), inverse.Id);
            Assert.Equal(reversal.OperationId, inverse.OperationId);
            var changes = await db.Set<StockChange>().Where(c => c.BatchId == inverse.Id).ToArrayAsync();
            foreach (var product in new[] { later, MenuData.Second })
                Assert.Contains(new StockChange(inverse.Id, product, StockStatus.SoldOut, StockStatus.Available, 2), changes);
        }
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(id, state.PublishedRevisionId);
        Assert.Null(state.DraftRevisionId);
        Assert.Equal(sequence + 1, state.Sequence);
        await VerifyGuards(db);
        Assert.Equal("ok", await db.Database.SqlQueryRaw<string>("SELECT integrity_check AS Value FROM pragma_integrity_check").SingleAsync());
    }
}
