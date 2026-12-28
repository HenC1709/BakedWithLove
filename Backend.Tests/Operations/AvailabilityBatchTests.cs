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
    private const string BatchesPath = AvailabilityPath + "/batches";

    private static AvailabilityBatchInput SingleBatch(OperationScenario scenario, long version = 0) =>
        new(scenario.Id, scenario.RevisionId, "available", [new(MenuData.First, version)]);

    private static async Task<JsonElement> ConfirmBatch(HttpClient client, AvailabilityBatchInput input, long sequence)
    {
        using var response = await client.PostAsJsonAsync(BatchesPath, input);
        var result = await DraftBody(response, HttpStatusCode.Created);
        var batchId = result.GetProperty("batchId").GetGuid();
        Assert.NotEqual(Guid.Empty, batchId);
        var expected = JsonSerializer.SerializeToElement(new
        {
            batchId,
            revisionId = input.RevisionId,
            sequence,
            items = input.Items.Select(i => new
            {
                productId = i.ProductId,
                stockVersion = i.StockVersion + 1,
                availability = input.Availability
            })
        });
        Assert.True(JsonElement.DeepEquals(expected, result));
        return result;
    }

    private static async Task CheckBatchReceipt(HttpClient client, AvailabilityBatchInput input, JsonElement result)
    {
        using var replay = await client.PostAsJsonAsync(BatchesPath, input with { Items = input.Items.Reverse().ToArray() });
        Assert.Equal(result.GetRawText(), (await DraftBody(replay, HttpStatusCode.Created)).GetRawText());
        using var read = await client.GetAsync(OperationsPath + input.OperationId);
        var body = await DraftBody(read);
        Assert.Equal(input.OperationId, body.GetProperty("operationId").GetGuid());
        Assert.Equal(201, body.GetProperty("status").GetInt32());
        Assert.Equal(result.GetRawText(), body.GetProperty("result").GetRawText());
    }

    private static async Task CheckBatchHistory(BakedWithLoveDbContext db, AvailabilityBatchInput input, JsonElement result)
    {
        var receipt = await db.Set<Operation>().SingleAsync(o => o.OperationId == input.OperationId);
        Assert.Equal(Account, receipt.AuthorId);
        Assert.Equal("availability.batch", receipt.Kind);
        Assert.Equal(201, receipt.StatusCode);
        Assert.Equal(result.GetRawText(), receipt.ResultJson);
        var batch = await db.Set<StockBatch>().SingleAsync(b => b.Id == result.GetProperty("batchId").GetGuid());
        Assert.Equal(receipt.AuthorId, batch.AuthorId);
        Assert.Equal(receipt.OperationId, batch.OperationId);
        Assert.Equal(input.RevisionId, batch.RevisionId);
        Assert.Equal(receipt.ConfirmedAtUtc, batch.CreatedAtUtc);
        Assert.Equal(result.GetProperty("sequence").GetInt64(), batch.Sequence);
        Assert.Null(batch.ReversesBatchId);
        var changes = await db.Set<StockChange>().Where(c => c.BatchId == batch.Id).ToDictionaryAsync(c => c.ProductId);
        Assert.Equal(input.Items.Length, changes.Count);
        var soldOut = input.Availability == "soldOut";
        foreach (var item in input.Items)
        {
            var change = changes[item.ProductId];
            Assert.Equal(soldOut ? StockStatus.Available : StockStatus.SoldOut, change.PreviousStatus);
            Assert.Equal(soldOut ? StockStatus.SoldOut : StockStatus.Available, change.NewStatus);
            Assert.Equal(item.StockVersion + 1, change.ResultingVersion);
        }
    }

    [Fact]
    public async Task ConfirmedSoldOutSurvivesBogotaMidnightWithoutAnotherWrite()
    {
        var clock = new TicketClock { Now = new DateTimeOffset(2027, 1, 1, 4, 59, 59, TimeSpan.Zero) };
        await using var scenario = new OperationScenario { ResultClock = clock };
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var batch = new AvailabilityBatchInput(scenario.Id, scenario.RevisionId, "soldOut", [new(MenuData.Second, 0)]);
        var result = await ConfirmBatch(client, batch, 8);

        async Task CheckMenu(DateOnly date)
        {
            await using var scope = scenario.App.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
            var menu = await db.ReadPublicMenuAsync(null, clock, default);
            Assert.Equal(date, menu.Service.LocalDate);
            Assert.Equal(scenario.RevisionId, menu.RevisionId);
            Assert.Equal(8, menu.Sequence);
            Assert.Equal("soldOut", Assert.Single(menu.Products, p => p.Id == MenuData.Second).Availability);
        }

        var before = await ReadAvailability(client);
        await CheckMenu(new DateOnly(2026, 12, 31));
        clock.Now = clock.Now.AddSeconds(1);
        await CheckMenu(new DateOnly(2027, 1, 1));
        Assert.Equal(before.GetRawText(), (await ReadAvailability(client)).GetRawText());
        await CheckBatchReceipt(client, batch, result);
        await CheckStockAudit(scenario, 8, 1, 1);
    }

    [Fact]
    public async Task AvailabilityBatchSingleAndMultipleMatchMenuAuditAndOriginalReceipts()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true, firstStockVersion: 4);
        var client = scenario.Client;
        await SetVisibility(client, MenuData.First, Retirement(scenario));
        var preview = await Preview(client);
        var before = await ReadAvailability(client);
        var first = before.GetProperty("items")[0];
        var one = SingleBatch(scenario, first.GetProperty("stockVersion").GetInt64()) with { OperationId = Guid.NewGuid() };
        var firstResult = await ConfirmBatch(client, one, 8);
        using var visitor = scenario.NewClient();
        using var intermediate = await visitor.GetAsync("/api/menu");
        var live = await DraftBody(intermediate);
        Assert.Equal(8, live.GetProperty("sequence").GetInt64());
        Assert.All(live.GetProperty("products").EnumerateArray(), p => Assert.Equal("available", p.GetProperty("availability").GetString()));
        var eligible = await ReadAvailability(client);
        var items = eligible.GetProperty("items").EnumerateArray().Select(i => new AvailabilityItem(
            i.GetProperty("productId").GetGuid(), i.GetProperty("stockVersion").GetInt64())).ToArray();
        Assert.Equal(new[] { new AvailabilityItem(MenuData.First, 5), new AvailabilityItem(MenuData.Second, 0) }, items);
        var both = new AvailabilityBatchInput(Guid.NewGuid(), scenario.RevisionId, "soldOut", items);
        var secondResult = await ConfirmBatch(client, both, 9);
        await CheckBatchReceipt(client, both, secondResult);
        await CheckBatchReceipt(client, one, firstResult);
        using var conflict = await client.PostAsJsonAsync(BatchesPath, both with { Availability = "available" });
        await CheckProblem(conflict, 409, "operation_conflict");

        var after = await ReadAvailability(client);
        Assert.Equal(9, after.GetProperty("sequence").GetInt64());
        Assert.Equal(scenario.RevisionId, after.GetProperty("revisionId").GetGuid());
        var versions = after.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("productId").GetGuid());
        Assert.Equal(6, versions[MenuData.First].GetProperty("stockVersion").GetInt64());
        Assert.Equal(1, versions[MenuData.Second].GetProperty("stockVersion").GetInt64());
        using var menu = await visitor.GetAsync("/api/menu");
        var published = await DraftBody(menu);
        Assert.Equal(9, published.GetProperty("sequence").GetInt64());
        Assert.Equal(scenario.RevisionId, published.GetProperty("revisionId").GetGuid());
        var products = published.GetProperty("products").EnumerateArray().ToArray();
        Assert.Equal(2, products.Length);
        foreach (var product in products)
        {
            var current = versions[product.GetProperty("id").GetGuid()];
            Assert.Equal("soldOut", product.GetProperty("availability").GetString());
            Assert.Equal("soldOut", current.GetProperty("availability").GetString());
            Assert.Equal(current.GetProperty("name").GetString(), product.GetProperty("name").GetString());
        }
        Assert.Equal(preview.GetRawText(), (await Preview(client)).GetRawText());

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await CheckBatchHistory(db, one, firstResult);
        await CheckBatchHistory(db, both, secondResult);
        Assert.Equal(2, await db.Set<StockBatch>().CountAsync());
        Assert.Equal(3, await db.Set<StockChange>().CountAsync());
        Assert.Equal(3, await db.Set<Operation>().CountAsync());
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(scenario.DraftId, state.DraftRevisionId);
        Assert.Equal(scenario.RevisionId, state.PublishedRevisionId);
        Assert.Equal(3, await db.Set<Product>().CountAsync());
        Assert.Equal(3, await db.Set<Revision>().CountAsync());
        Assert.Equal(3, await db.Set<ProductEntryRow>().CountAsync(e => e.ProductId == MenuData.First && e.PhotoId == MenuData.PhotoId));
        Assert.Equal(3, await db.Set<Stock>().CountAsync());
        await VerifyGuards(db);
        Assert.Equal("ok", await db.Database.SqlQueryRaw<string>("SELECT integrity_check AS Value FROM pragma_integrity_check").SingleAsync());
    }

    [Fact]
    public async Task AvailabilityBatchConflictsRejectWholeSelection()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var before = await ReadAvailability(client);
        var input = SingleBatch(scenario);
        using var wrong = await client.PostAsJsonAsync(BatchesPath, input with { RevisionId = scenario.DraftId });
        await CheckProblem(wrong, 409, "revision_conflict");
        foreach (var invalid in new AvailabilityBatchInput[]
        {
            input with { Items = [] },
            input with { Items = [input.Items[0], input.Items[0]] },
            input with { Availability = "soldOut" },
            input with { Items = [input.Items[0], new(MenuData.Second, 0)] }
        })
        {
            using var rejected = await client.PostAsJsonAsync(BatchesPath, invalid);
            await CheckProblem(rejected, 422, "invalid_batch");
        }

        var draft = await ReadEditedDraft(scenario);
        var retired = draft.GetProperty("products").EnumerateArray().Single(p =>
            p.GetProperty("visibility").GetString() == "retired").GetProperty("id").GetGuid();
        using var added = await SendEdit(client, AddProduct, EditBody(scenario, AddProduct, 3, Guid.NewGuid()));
        var pending = (await DraftBody(added, HttpStatusCode.Created)).GetProperty("productId").GetGuid();
        var absent = Guid.NewGuid();
        var mixed = input with
        {
            Items = [input.Items[0], new(retired, 0), new(pending, 0), new(absent, 0), new(MenuData.Second, 1)]
        };
        using var failed = await client.PostAsJsonAsync(BatchesPath, mixed);
        await CheckProblem(failed, 409, "stock_conflict");
        var detail = await failed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(new[] { retired, pending, absent, MenuData.Second },
            detail.GetProperty("conflictingProductIds").EnumerateArray().Select(p => p.GetGuid()));
        Assert.Equal(before.GetRawText(), (await ReadAvailability(client)).GetRawText());
        using var missing = await client.GetAsync(scenario.Path);
        await CheckProblem(missing, 404, "not_found");
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.False(await db.Set<Stock>().AnyAsync(s => s.ProductId == pending));
        Assert.False(await db.Set<StockBatch>().AnyAsync());
        Assert.False(await db.Set<StockChange>().AnyAsync());
        Assert.Equal(1, await db.Set<Operation>().CountAsync());
    }
}
