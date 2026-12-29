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

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static string UndoPath(JsonElement result) => $"{BatchesPath}/{result.GetProperty("batchId").GetGuid()}/undo";

    private static async Task CheckUndoCounts(OperationScenario scenario, int operations, long sequence)
    {
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.Equal(operations, await db.Set<Operation>().CountAsync());
        Assert.Equal(sequence, (await db.Set<SiteState>().SingleAsync()).Sequence);
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT count(*) AS Value FROM SyntheticEffects").SingleAsync());
    }

    private static async Task RejectUndo(HttpClient client, string path, AvailabilityUndoInput input, int status, string code)
    {
        using var response = await client.PostAsJsonAsync(path, input);
        await CheckProblem(response, status, code);
    }

    private static async Task<JsonElement> ConfirmUndo(HttpClient client, string path, AvailabilityUndoInput input)
    {
        using var response = await client.PostAsJsonAsync(path, input);
        return await DraftBody(response, HttpStatusCode.Created);
    }

    private static async Task<AvailabilityBatchInput> PrepareStock(OperationScenario scenario, bool many, bool sellOut)
    {
        var first = new AvailabilityItem(MenuData.First, 0);
        var second = new AvailabilityItem(MenuData.Second, 0);
        if (many)
        {
            var seed = new AvailabilityBatchInput(Guid.NewGuid(), scenario.RevisionId,
                sellOut ? "available" : "soldOut", [sellOut ? first : second]);
            await ConfirmBatch(scenario.Client, seed, 8);
            if (sellOut) first = first with { StockVersion = 1 };
            else second = second with { StockVersion = 1 };
        }
        return new(scenario.Id, scenario.RevisionId, sellOut ? "soldOut" : "available",
            many ? [second, first] : [sellOut ? second : first]);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task AvailabilityUndoRestoresAllProductsWithNewVersions(bool many, bool sellOut)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var input = await PrepareStock(scenario, many, sellOut);
        var preview = await Preview(client);
        var original = await ConfirmBatch(client, input, many ? 9 : 8);
        var path = UndoPath(original);
        var undo = new AvailabilityUndoInput(Guid.NewGuid(), scenario.RevisionId);
        var result = await ConfirmUndo(client, path, undo);
        var id = result.GetProperty("batchId").GetGuid();
        long sequence = many ? 10 : 9;
        Assert.Equal(sequence, result.GetProperty("sequence").GetInt64());
        Assert.Equal(scenario.RevisionId, result.GetProperty("revisionId").GetGuid());
        var fresh = undo with { OperationId = Guid.NewGuid() };
        await RejectUndo(client, path, fresh, 422, "invalid_batch");
        await RejectUndo(client, UndoPath(result), fresh, 422, "invalid_batch");
        await RejectUndo(client, UndoPath(result), undo, 409, "operation_conflict");
        Assert.Equal(result.GetRawText(), (await ConfirmUndo(client, path, undo)).GetRawText());
        using var recovered = await client.GetAsync(OperationsPath + undo.OperationId);
        Assert.Equal(result.GetRawText(), (await DraftBody(recovered)).GetProperty("result").GetRawText());
        await CheckBatchReceipt(client, input, original);
        var admin = await ReadAvailability(client);
        using var visitor = scenario.NewClient();
        using var response = await visitor.GetAsync("/api/menu");
        var menu = await DraftBody(response);
        Assert.Equal(sequence, admin.GetProperty("sequence").GetInt64());
        Assert.Equal(sequence, menu.GetProperty("sequence").GetInt64());
        Assert.Equal(preview.GetRawText(), (await Preview(client)).GetRawText());

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await CheckBatchHistory(db, input, original);
        var batch = await db.Set<StockBatch>().SingleAsync(b => b.Id == id);
        Assert.Equal(original.GetProperty("batchId").GetGuid(), batch.ReversesBatchId);
        Assert.Equal(new StockBatch(id, Account, undo.OperationId, scenario.RevisionId, sequence, batch.CreatedAtUtc,
            batch.ReversesBatchId), batch);
        var receipt = await db.Set<Operation>().SingleAsync(o => o.OperationId == undo.OperationId);
        Assert.Equal("availability.undo", receipt.Kind);
        Assert.Equal(batch.CreatedAtUtc, receipt.ConfirmedAtUtc);
        Assert.Equal(result.GetRawText(), receipt.ResultJson);
        var changes = await db.Set<StockChange>().Where(c => c.BatchId == id).ToDictionaryAsync(c => c.ProductId);
        Assert.Equal(input.Items.Length, changes.Count);
        Assert.Equal(changes.Count, result.GetProperty("items").GetArrayLength());
        foreach (var item in input.Items)
        {
            Assert.Equal(new StockChange(id, item.ProductId, sellOut ? StockStatus.SoldOut : StockStatus.Available,
                sellOut ? StockStatus.Available : StockStatus.SoldOut, item.StockVersion + 2), changes[item.ProductId]);
            var status = sellOut ? "available" : "soldOut";
            foreach (var view in new[] { result, admin })
            {
                var row = view.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("productId").GetGuid() == item.ProductId);
                Assert.Equal(item.StockVersion + 2, row.GetProperty("stockVersion").GetInt64());
                Assert.Equal(status, row.GetProperty("availability").GetString());
            }
            var product = menu.GetProperty("products").EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == item.ProductId);
            Assert.Equal(status, product.GetProperty("availability").GetString());
        }
        Assert.Equal(many ? 3 : 2, await db.Set<StockBatch>().CountAsync());
        Assert.Equal(many ? 5 : 2, await db.Set<StockChange>().CountAsync());
        await CheckUndoCounts(scenario, many ? 3 : 2, sequence);
        await VerifyGuards(db);
        Assert.Equal("ok", await db.Database.SqlQueryRaw<string>("SELECT integrity_check AS Value FROM pragma_integrity_check").SingleAsync());
    }

    [Fact]
    public async Task AvailabilityUndoRequiresExactVersionsEvenAfterReturningToSameStatus()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var original = await ConfirmBatch(client, await PrepareStock(scenario, true, true), 9);
        var undo = new AvailabilityUndoInput(Guid.NewGuid(), scenario.RevisionId);
        foreach (var version in new[] { 2, 3 })
        {
            var update = SingleBatch(scenario, version) with
            {
                OperationId = Guid.NewGuid(),
                Availability = version == 2 ? "available" : "soldOut"
            };
            await ConfirmBatch(client, update, 8 + version);
            var snapshot = await ReadAvailability(client);
            using var response = await client.PostAsJsonAsync(UndoPath(original), undo);
            await CheckProblem(response, 409, "stock_conflict");
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(MenuData.First, Assert.Single(problem.GetProperty("conflictingProductIds").EnumerateArray()).GetGuid());
            Assert.Equal(snapshot.GetRawText(), (await ReadAvailability(client)).GetRawText());
            await CheckUndoCounts(scenario, version + 1, version + 8);
        }
    }

    [Fact]
    public async Task AvailabilityUndoAllowsUnrelatedChangesAndReplayAcrossPublication()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var original = await ConfirmBatch(client, SingleBatch(scenario), 8);
        var unrelated = new AvailabilityBatchInput(Guid.NewGuid(), scenario.RevisionId, "soldOut", [new(MenuData.Second, 0)]);
        var other = await ConfirmBatch(client, unrelated, 9);
        var undo = new AvailabilityUndoInput(Guid.NewGuid(), scenario.RevisionId);
        var result = await ConfirmUndo(client, UndoPath(original), undo);
        Assert.Equal(10, result.GetProperty("sequence").GetInt64());
        var after = await ReadAvailability(client);
        Assert.Equal(1, after.GetProperty("items")[1].GetProperty("stockVersion").GetInt64());
        Assert.All(after.GetProperty("items").EnumerateArray(), i => Assert.Equal("soldOut", i.GetProperty("availability").GetString()));
        await SetVisibility(client, MenuData.First, Retirement(scenario) with { OperationId = Guid.NewGuid() });
        var publication = ReviewedPublication(Guid.NewGuid(), await Preview(client));
        using var published = await client.PostAsJsonAsync(Publications, publication);
        Assert.Equal(HttpStatusCode.Created, published.StatusCode);
        var fresh = undo with { OperationId = Guid.NewGuid() };
        await RejectUndo(client, UndoPath(other), fresh, 409, "revision_conflict");
        await RejectUndo(client, UndoPath(other), fresh with { RevisionId = scenario.DraftId }, 409, "revision_conflict");
        Assert.Equal(result.GetRawText(), (await ConfirmUndo(client, UndoPath(original), undo)).GetRawText());
        await CheckUndoCounts(scenario, 5, 11);
    }
}
