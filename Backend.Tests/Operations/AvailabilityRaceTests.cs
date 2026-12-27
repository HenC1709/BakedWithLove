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
    private static async Task<(JsonElement First, JsonElement? Second)> RunStockRace(OperationScenario scenario,
        Func<Task<HttpResponseMessage>> first, Func<Task<HttpResponseMessage>> second, string? rejection)
    {
        var before = await ReadAvailability(scenario.Client);
        scenario.Probe.BeforeCommit = async () =>
        {
            scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(20));
        };
        var winner = first();
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var contender = second();
        try
        {
            await scenario.WaitForSecondWriter();
            Assert.False(contender.IsCompleted);
            Assert.Equal(before.GetRawText(), (await ReadAvailability(scenario.Client)).GetRawText());
        }
        finally { scenario.Release.TrySetResult(); }

        using var a = await winner;
        using var b = await contender;
        var result = await DraftBody(a, HttpStatusCode.Created);
        Assert.Equal(before.GetProperty("sequence").GetInt64() + 1, result.GetProperty("sequence").GetInt64());
        if (rejection == null) return (result, await DraftBody(b, HttpStatusCode.Created));
        await CheckProblem(b, rejection == "invalid_batch" ? 422 : 409, rejection);
        if (rejection == "stock_conflict")
        {
            var problem = await b.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(MenuData.First, Assert.Single(problem.GetProperty("conflictingProductIds").EnumerateArray()).GetGuid());
        }
        return (result, null);
    }

    private static async Task CheckStockAudit(OperationScenario scenario, long sequence, int batches, int changes,
        Guid? publication = null)
    {
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(sequence, state.Sequence);
        Assert.Equal(publication ?? scenario.RevisionId, state.PublishedRevisionId);
        Assert.Equal(publication == null ? scenario.DraftId : (Guid?)null, state.DraftRevisionId);
        var history = await db.Set<StockBatch>().OrderBy(b => b.Sequence).ToArrayAsync();
        Assert.Equal(batches, history.Length);
        var rows = await db.Set<StockChange>().ToArrayAsync();
        Assert.Equal(changes, rows.Length);
        var receipts = await db.Set<Operation>().Where(o => o.Kind == "availability.batch" || o.Kind == "availability.undo")
            .ToDictionaryAsync(o => o.OperationId);
        Assert.Equal(batches, receipts.Count);
        var stocks = await db.Set<Stock>().ToDictionaryAsync(s => s.ProductId);
        Assert.Equal(3, stocks.Count);
        var versions = stocks.Keys.ToDictionary(id => id, _ => 0L);
        var statuses = stocks.Keys.ToDictionary(id => id, id => id == MenuData.First ? StockStatus.SoldOut : StockStatus.Available);
        long next = 7;
        foreach (var batch in history)
        {
            Assert.Equal(++next, batch.Sequence);
            Assert.Equal(scenario.RevisionId, batch.RevisionId);
            Assert.Equal(Account, batch.AuthorId);
            var receipt = receipts[batch.OperationId];
            Assert.Equal(batch.AuthorId, receipt.AuthorId);
            Assert.Equal(batch.CreatedAtUtc, receipt.ConfirmedAtUtc);
            Assert.Equal(batch.ReversesBatchId == null ? "availability.batch" : "availability.undo", receipt.Kind);
            Assert.Equal(201, receipt.StatusCode);
            var result = JsonSerializer.Deserialize<JsonElement>(receipt.ResultJson!);
            Assert.Equal(batch.Id, result.GetProperty("batchId").GetGuid());
            Assert.Equal(batch.Sequence, result.GetProperty("sequence").GetInt64());
            Assert.Equal(batch.RevisionId, result.GetProperty("revisionId").GetGuid());
            var items = result.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("productId").GetGuid());
            Assert.NotEmpty(items);
            var affected = rows.Where(r => r.BatchId == batch.Id).ToArray();
            Assert.Equal(affected.Length, items.Count);
            foreach (var change in affected)
            {
                var product = change.ProductId;
                Assert.Equal(statuses[product], change.PreviousStatus);
                Assert.NotEqual(change.PreviousStatus, change.NewStatus);
                Assert.Equal(++versions[product], change.ResultingVersion);
                statuses[product] = change.NewStatus;
                Assert.Equal(change.ResultingVersion, items[product].GetProperty("stockVersion").GetInt64());
                Assert.Equal(change.NewStatus == StockStatus.Available ? "available" : "soldOut",
                    items[product].GetProperty("availability").GetString());
                if (batch.ReversesBatchId is Guid original)
                {
                    var prior = Assert.Single(rows, r => r.BatchId == original && r.ProductId == product);
                    Assert.Equal(prior.PreviousStatus, change.NewStatus);
                    Assert.Equal(prior.ResultingVersion + 1, change.ResultingVersion);
                }
            }
        }
        foreach (var stock in stocks.Values)
        {
            Assert.Equal(versions[stock.ProductId], stock.StockVersion);
            Assert.Equal(statuses[stock.ProductId], stock.Status);
        }
        await VerifyGuards(db);
        Assert.Equal("ok", await db.Database.SqlQueryRaw<string>("SELECT integrity_check AS Value FROM pragma_integrity_check").SingleAsync());
    }

    private static async Task CheckStockLookup(HttpClient client, Guid key, JsonElement? result)
    {
        using var response = await client.GetAsync(OperationsPath + key);
        if (result == null) await CheckProblem(response, 404, "not_found");
        else
        {
            var receipt = await DraftBody(response);
            Assert.Equal(key, receipt.GetProperty("operationId").GetGuid());
            Assert.Equal(201, receipt.GetProperty("status").GetInt32());
            Assert.Equal(result.Value.GetRawText(), receipt.GetProperty("result").GetRawText());
        }
    }

    [Theory]
    [InlineData("overlap", true)]
    [InlineData("overlap", false)]
    [InlineData("independent", true)]
    [InlineData("independent", false)]
    [InlineData("undoChange", true)]
    [InlineData("undoChange", false)]
    [InlineData("twoUndos", true)]
    [InlineData("batchReplay", true)]
    [InlineData("undoReplay", true)]
    [InlineData("sharedKey", true)]
    [InlineData("sharedKey", false)]
    public async Task AvailabilityRaceSerializesStockWriters(string mode, bool leftFirst)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var other = scenario.NewClient();
        await LoginAsEditor(other);
        other.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(other));
        var client = scenario.Client;
        var draft = await ReadEditedDraft(scenario);
        var seed = SingleBatch(scenario);
        var original = await ConfirmBatch(client, seed, 8);
        var path = UndoPath(original);
        var single = new AvailabilityBatchInput(Guid.NewGuid(), scenario.RevisionId, "soldOut", [new(MenuData.First, 1)]);
        var both = single with { OperationId = Guid.NewGuid(), Items = [new(MenuData.First, 1), new(MenuData.Second, 0)] };
        var secondOnly = both with { Items = [both.Items[1]] };
        var undo = new AvailabilityUndoInput(mode == "sharedKey" ? both.OperationId : Guid.NewGuid(), scenario.RevisionId);
        var another = undo with { OperationId = mode == "twoUndos" ? Guid.NewGuid() : undo.OperationId };
        var leftUndo = mode is "undoChange" or "twoUndos" or "undoReplay" or "sharedKey";
        var rightUndo = mode is "twoUndos" or "undoReplay";
        var left = mode == "batchReplay" ? both : single;
        var right = mode switch
        {
            "independent" => secondOnly,
            "batchReplay" => both with { Items = both.Items.Reverse().ToArray() },
            _ => both
        };
        Task<HttpResponseMessage> Left() => leftUndo ? client.PostAsJsonAsync(path, undo) : client.PostAsJsonAsync(BatchesPath, left);
        Task<HttpResponseMessage> Right() => rightUndo ? other.PostAsJsonAsync(path, another) : other.PostAsJsonAsync(BatchesPath, right);
        var error = mode switch
        {
            "overlap" or "undoChange" => "stock_conflict",
            "twoUndos" => "invalid_batch",
            "sharedKey" => "operation_conflict",
            _ => null
        };

        var (first, second) = await RunStockRace(scenario, leftFirst ? Left : Right, leftFirst ? Right : Left, error);
        var leftId = leftUndo ? undo.OperationId : left.OperationId;
        var rightId = rightUndo ? another.OperationId : right.OperationId;
        await CheckStockLookup(client, leftFirst ? leftId : rightId, first);
        if (leftId != rightId) await CheckStockLookup(other, leftFirst ? rightId : leftId, second);
        if (mode is "batchReplay" or "undoReplay") Assert.Equal(first.GetRawText(), second!.Value.GetRawText());
        var independent = mode == "independent";
        if (independent) Assert.Equal(10, second!.Value.GetProperty("sequence").GetInt64());
        var multiple = mode == "batchReplay" || !leftFirst && !independent;
        var after = await ReadAvailability(client);
        var items = after.GetProperty("items");
        Assert.Equal(2, items[0].GetProperty("stockVersion").GetInt64());
        Assert.Equal(independent || multiple ? 1 : 0, items[1].GetProperty("stockVersion").GetInt64());
        Assert.Equal(draft.GetRawText(), (await ReadEditedDraft(scenario)).GetRawText());
        await CheckStockAudit(scenario, independent ? 10 : 9, independent ? 3 : 2, independent || multiple ? 3 : 2);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await CheckBatchHistory(db, seed, original);
        var won = await db.Set<StockBatch>().SingleAsync(b => b.Sequence == 9);
        Assert.Equal(leftFirst && leftUndo ? original.GetProperty("batchId").GetGuid() : (Guid?)null, won.ReversesBatchId);
    }
}
