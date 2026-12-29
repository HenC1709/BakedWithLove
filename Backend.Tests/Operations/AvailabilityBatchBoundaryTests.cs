using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Identity;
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
    [Fact]
    public async Task AvailabilityBatchRequiresStrictInput()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var input = SingleBatch(scenario);
        var json = JsonSerializer.Serialize(input, JsonSerializerOptions.Web);
        foreach (var body in new[]
        {
            "{", "null", "{}", json.Replace("available", "Available"),
            json.Replace("\"stockVersion\":0", "\"stockVersion\":0,\"stockVersion\":1"),
            json.Replace("\"stockVersion\":0", "\"stockVersion\":\"0\""),
            json.Replace(",\"stockVersion\":0", ""),
            json.Replace("\"stockVersion\":0", "\"stockVersion\":-1"),
            json.Replace("\"stockVersion\":0", "\"stockVersion\":0,\"other\":1"),
            json.Replace("\"items\":[", "\"items\":[null,"),
            json.Replace(input.OperationId.ToString(), Guid.Empty.ToString()),
            json.Replace(input.RevisionId.ToString(), Guid.Empty.ToString()),
            json.Replace(MenuData.First.ToString(), Guid.Empty.ToString()),
            json[..^1] + ",\"batchId\":1}"
        })
        {
            using var response = await scenario.Client.PostAsync(BatchesPath, new StringContent(body, Encoding.UTF8, "application/json"));
            await CheckProblem(response, 400, "invalid_request");
        }
        using var text = await scenario.Client.PostAsync(BatchesPath, new StringContent(json));
        await CheckProblem(text, 400, "invalid_request");
        await scenario.AssertRows(0, 7);
    }

    [Fact]
    public async Task AvailabilityBatchRequiresIndependentPermissionAndSessionToken()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var input = SingleBatch(scenario);
        using var anonymous = scenario.NewClient();
        anonymous.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(anonymous));
        using var challenge = await anonymous.PostAsJsonAsync(BatchesPath, input);
        await CheckProblem(challenge, 401, "unauthenticated");
        await RevokeOperationAccess(scenario, "permission", "edit");
        await RevokeOperationAccess(scenario, "permission", "publish");
        using var operatorClient = scenario.NewClient();
        await LoginAsEditor(operatorClient);
        using var missing = await operatorClient.PostAsJsonAsync(BatchesPath, input);
        await CheckProblem(missing, 400, "invalid_csrf");
        await scenario.AssertRows(0, 7);
        operatorClient.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(operatorClient));
        var confirmed = await ConfirmBatch(operatorClient, input, 8);
        await CheckBatchReceipt(operatorClient, input, confirmed);
        await RevokeOperationAccess(scenario, "permission");
        using var revoked = await operatorClient.PostAsJsonAsync(BatchesPath, input);
        await CheckProblem(revoked, 401, "unauthenticated");
        using var restricted = scenario.NewClient();
        await LoginAsEditor(restricted);
        restricted.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(restricted));
        using var forbidden = await restricted.PostAsJsonAsync(BatchesPath, input);
        await CheckProblem(forbidden, 403, "forbidden");
        using var denied = await restricted.GetAsync(scenario.Path);
        await CheckProblem(denied, 403, "forbidden");
    }

    [Fact]
    public async Task AvailabilityBatchRevalidatesAccessAfterMiddleware()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        scenario.Probe.BeforeBegin = async () =>
        {
            scenario.Probe.BeforeBegin = null;
            await RevokeOperationAccess(scenario, "permission");
        };
        using var denied = await scenario.Client.PostAsJsonAsync(BatchesPath, SingleBatch(scenario));
        await CheckProblem(denied, 401, "unauthenticated");
        Assert.Null(scenario.Probe.BeforeBegin);
        await scenario.AssertRows(0, 7);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.False(await db.Set<StockBatch>().AnyAsync());
        Assert.False(await db.Set<StockChange>().AnyAsync());
        Assert.Equal(StockStatus.SoldOut, (await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First)).Status);
    }

    [Fact]
    public async Task AvailabilityBatchDoesNotRepairMissingStockOrSavePartialResults()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.Equal(1, await db.Set<Stock>().Where(s => s.ProductId == MenuData.Second).ExecuteDeleteAsync());
        var single = SingleBatch(scenario);
        var mixed = single with { Items = [single.Items[0], new(MenuData.Second, 0)] };
        using var conflict = await scenario.Client.PostAsJsonAsync(BatchesPath, mixed);
        await CheckProblem(conflict, 409, "stock_conflict");
        var details = await conflict.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(MenuData.Second, Assert.Single(details.GetProperty("conflictingProductIds").EnumerateArray()).GetGuid());
        using var invalid = await scenario.Client.PostAsJsonAsync(BatchesPath, single);
        await CheckProblem(invalid, 503, "publication_unavailable");
        await scenario.AssertRows(0, 7);
        Assert.False(await db.Set<Stock>().AnyAsync(s => s.ProductId == MenuData.Second));
        var first = await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First);
        Assert.Equal(StockStatus.SoldOut, first.Status);
        Assert.Equal(0, first.StockVersion);
        Assert.False(await db.Set<StockBatch>().AnyAsync());
        Assert.False(await db.Set<StockChange>().AnyAsync());
    }

    [Fact]
    public async Task AvailabilityBatchRetentionPreservesAuditAndAuthorIsolation()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var input = SingleBatch(scenario);
        var original = await ConfirmBatch(scenario.Client, input, 8);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Id = "other-id", UserName = "another", IsActive = true };
        Assert.True((await users.CreateAsync(user, TestPassword)).Succeeded);
        Assert.True((await users.AddClaimAsync(user, new Claim(EditorialIdentity.PermissionClaim, "availability"))).Succeeded);
        using var other = scenario.NewClient();
        using var login = await Submit(other, await RequestToken(other), name: "another");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var hidden = await other.GetAsync(scenario.Path);
        await CheckProblem(hidden, 404, "not_found");

        scenario.Advance(TimeSpan.FromDays(7) - TimeSpan.FromTicks(1));
        await CheckBatchReceipt(scenario.Client, input, original);
        scenario.Advance(TimeSpan.FromTicks(1));
        using var expired = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(expired, 404, "not_found");
        Assert.Equal(1, await scenario.Sweep());
        using var reuse = await scenario.Client.PostAsJsonAsync(BatchesPath, input);
        await CheckProblem(reuse, 409, "operation_conflict");
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var marker = await db.Set<Operation>().SingleAsync();
        Assert.Null(marker.ResultJson);
        Assert.NotNull(marker.ClearedAtUtc);
        var batch = await db.Set<StockBatch>().SingleAsync();
        Assert.Equal(original.GetProperty("batchId").GetGuid(), batch.Id);
        Assert.Equal(marker.OperationId, batch.OperationId);
        Assert.Equal(batch.Id, (await db.Set<StockChange>().SingleAsync()).BatchId);
        Assert.Equal(8, (await db.Set<SiteState>().SingleAsync()).Sequence);
    }

    [Theory]
    [InlineData("save")]
    [InlineData("commit")]
    [InlineData("expiry")]
    public async Task AvailabilityBatchRollbackRestoresEveryChangeAndReceipt(string point)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var initial = SingleBatch(scenario);
        var baseline = await ConfirmBatch(client, initial, 8);
        var snapshot = await ReadAvailability(client);
        var input = new AvailabilityBatchInput(Guid.NewGuid(), scenario.RevisionId, "soldOut",
            [new(MenuData.First, 1), new(MenuData.Second, 0)]);
        var saved = false;
        scenario.Probe.AfterSave = async db =>
        {
            scenario.Probe.AfterSave = null;
            Assert.NotNull(db.Database.CurrentTransaction);
            Assert.Equal(2, await db.Set<StockBatch>().CountAsync());
            Assert.Equal(3, await db.Set<StockChange>().CountAsync());
            Assert.Equal(2, await db.Set<Operation>().CountAsync());
            Assert.Equal(2, await db.Set<Stock>().CountAsync(s => s.Status == StockStatus.SoldOut));
            Assert.Equal(8, (await db.Set<SiteState>().AsNoTracking().SingleAsync()).Sequence);
            saved = true;
            if (point == "save") throw new IOException("Fallo después del guardado.");
            if (point == "expiry") ticketClock.Now = ticketClock.Now.AddHours(8);
        };
        if (point == "commit")
            scenario.Probe.BeforeCommit = async () =>
            {
                Assert.Equal(snapshot.GetRawText(), (await ReadAvailability(client)).GetRawText());
                throw new IOException("Fallo antes de confirmar.");
            };
        using var failure = await client.PostAsJsonAsync(BatchesPath, input);
        Assert.True(saved);
        await CheckProblem(failure, point == "expiry" ? 401 : 503,
            point == "expiry" ? "unauthenticated" : "authentication_unavailable");

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await CheckBatchHistory(db, initial, baseline);
        Assert.Equal(1, await db.Set<Operation>().CountAsync());
        Assert.Equal(1, await db.Set<StockBatch>().CountAsync());
        Assert.Equal(1, await db.Set<StockChange>().CountAsync());
        Assert.Equal(8, (await db.Set<SiteState>().SingleAsync()).Sequence);
        var stock = await db.Set<Stock>().AsNoTracking().ToDictionaryAsync(s => s.ProductId);
        Assert.Equal(1, stock[MenuData.First].StockVersion);
        Assert.Equal(0, stock[MenuData.Second].StockVersion);
        Assert.All(stock.Values, s => Assert.Equal(StockStatus.Available, s.Status));
        if (point == "expiry") return;
        using var absent = await client.GetAsync(OperationsPath + input.OperationId);
        await CheckProblem(absent, 404, "not_found");
        var confirmed = await ConfirmBatch(client, input, 9);
        await CheckBatchHistory(db, input, confirmed);
        Assert.Equal(2, await db.Set<StockBatch>().CountAsync());
        Assert.Equal(3, await db.Set<StockChange>().CountAsync());
    }
}
