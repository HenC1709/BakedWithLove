using System.Security.Claims;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Identity;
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
    [Theory]
    [InlineData("mixed")]
    [InlineData("empty")]
    [InlineData("missing")]
    [InlineData("receipt")]
    [InlineData("fingerprint")]
    [InlineData("kind")]
    [InlineData("stock")]
    [InlineData("marker")]
    [InlineData("sequence")]
    public async Task AvailabilityUndoRejectsInconsistentEvidence(string defect)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var input = await PrepareStock(scenario, true, true);
        var original = await ConfirmBatch(client, input, 9);
        var id = original.GetProperty("batchId").GetGuid();
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var changes = db.Set<StockChange>().Where(c => c.BatchId == id);
        var second = changes.Where(c => c.ProductId == MenuData.Second);
        var operation = db.Set<Operation>().Where(o => o.OperationId == input.OperationId);
        var batch = db.Set<StockBatch>().Where(b => b.Id == id);
        if (defect is "mixed" or "marker" or "stock")
        {
            scenario.Advance(TimeSpan.FromDays(7));
            Assert.Equal(2, await scenario.Sweep());
        }
        var affected = defect switch
        {
            "mixed" => await second.ExecuteUpdateAsync(s => s.SetProperty(c => c.PreviousStatus, StockStatus.SoldOut)
                .SetProperty(c => c.NewStatus, StockStatus.Available)),
            "empty" => await changes.ExecuteDeleteAsync(),
            "missing" => await second.ExecuteDeleteAsync(),
            "receipt" => await operation.ExecuteUpdateAsync(s => s.SetProperty(o => o.ResultJson,
                original.GetRawText().Replace("soldOut", "available"))),
            "fingerprint" => await operation.ExecuteUpdateAsync(s => s.SetProperty(o => o.Fingerprint, new byte[32])),
            "kind" => await operation.ExecuteUpdateAsync(s => s.SetProperty(o => o.Kind, "availability.undo")),
            "stock" => await db.Set<Stock>().Where(s => s.ProductId == MenuData.Second)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, StockStatus.Available)),
            "marker" => await batch.ExecuteUpdateAsync(s => s.SetProperty(b => b.CreatedAtUtc, b => b.CreatedAtUtc + 1)),
            "sequence" => await batch.ExecuteUpdateAsync(s => s.SetProperty(b => b.Sequence, 10)),
            _ => throw new ArgumentException(defect)
        };
        Assert.Equal(defect == "empty" ? 2 : 1, affected);
        var before = await ReadAvailability(client);
        var history = await changes.AsNoTracking().OrderBy(c => c.ProductId).ToArrayAsync();
        var prior = await batch.AsNoTracking().SingleAsync();
        var receipt = JsonSerializer.Serialize(await operation.AsNoTracking().SingleAsync());
        await RejectUndo(client, UndoPath(original), new(Guid.NewGuid(), scenario.RevisionId), 422, "invalid_batch");
        Assert.Equal(before.GetRawText(), (await ReadAvailability(client)).GetRawText());
        Assert.Equal(history, await changes.AsNoTracking().OrderBy(c => c.ProductId).ToArrayAsync());
        Assert.Equal(prior, await batch.AsNoTracking().SingleAsync());
        Assert.Equal(receipt, JsonSerializer.Serialize(await operation.AsNoTracking().SingleAsync()));
        Assert.Equal(2, await db.Set<StockBatch>().CountAsync());
        await CheckUndoCounts(scenario, 2, 9);
        await VerifyGuards(db);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AvailabilityUndoOutlivesOriginalReceipt(bool clean)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var input = await PrepareStock(scenario, true, false);
        var path = UndoPath(await ConfirmBatch(client, input, 9));
        scenario.Advance(TimeSpan.FromDays(7));
        if (clean) Assert.Equal(2, await scenario.Sweep());
        using var absent = await client.GetAsync(scenario.Path);
        await CheckProblem(absent, 404, "not_found");
        var undo = new AvailabilityUndoInput(Guid.NewGuid(), scenario.RevisionId);
        var result = await ConfirmUndo(client, path, undo);
        Assert.Equal(10, result.GetProperty("sequence").GetInt64());
        Assert.Equal(2, result.GetProperty("items").GetArrayLength());
        Assert.All(result.GetProperty("items").EnumerateArray(), i => Assert.Equal("soldOut", i.GetProperty("availability").GetString()));
        scenario.Advance(TimeSpan.FromDays(7));
        using var expired = await client.GetAsync(OperationsPath + undo.OperationId);
        await CheckProblem(expired, 404, "not_found");
        await RejectUndo(client, path, undo, 409, "operation_conflict");
        Assert.Equal(clean ? 1 : 3, await scenario.Sweep());
        await RejectUndo(client, path, undo, 409, "operation_conflict");
        await RejectUndo(client, path, undo with { OperationId = Guid.NewGuid() }, 422, "invalid_batch");
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.Equal(3, await db.Set<Operation>().CountAsync(o => o.ClearedAtUtc != null && o.ResultJson == null));
        Assert.Equal(3, await db.Set<StockBatch>().CountAsync());
        Assert.Equal(5, await db.Set<StockChange>().CountAsync());
        await CheckUndoCounts(scenario, 3, 10);
    }

    [Fact]
    public async Task AvailabilityUndoProtectsAuthorAndRecovery()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var path = UndoPath(await ConfirmBatch(client, SingleBatch(scenario), 8));
        var undo = new AvailabilityUndoInput(Guid.NewGuid(), scenario.RevisionId);
        await RejectUndo(client, $"{BatchesPath}/{Guid.NewGuid()}/undo", undo, 404, "not_found");
        await RejectUndo(client, $"{BatchesPath}/invalid/undo", undo, 400, "invalid_request");
        await RejectUndo(client, path, undo with { OperationId = Guid.Empty }, 400, "invalid_request");
        using var extra = await client.PostAsJsonAsync(path, new { undo.OperationId, undo.RevisionId, items = Array.Empty<Guid>() });
        await CheckProblem(extra, 400, "invalid_request");
        using var anonymous = scenario.NewClient();
        anonymous.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(anonymous));
        await RejectUndo(anonymous, path, undo, 401, "unauthenticated");
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Id = "other-id", UserName = "another", IsActive = true };
        Assert.True((await users.CreateAsync(user, TestPassword)).Succeeded);
        Assert.True((await users.AddClaimAsync(user, new Claim(EditorialIdentity.PermissionClaim, "availability"))).Succeeded);
        using var other = scenario.NewClient();
        using var login = await Submit(other, await RequestToken(other), name: "another");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        other.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(other));
        await RejectUndo(other, path, undo, 404, "not_found");
        await RevokeOperationAccess(scenario, "permission", "edit");
        await RevokeOperationAccess(scenario, "permission", "publish");
        using var owner = scenario.NewClient();
        await LoginAsEditor(owner);
        await RejectUndo(owner, path, undo, 400, "invalid_csrf");
        owner.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(owner));
        await ConfirmUndo(owner, path, undo);
        using var hidden = await other.GetAsync(OperationsPath + undo.OperationId);
        await CheckProblem(hidden, 404, "not_found");
        scenario.Probe.BeforeBegin = async () =>
        {
            scenario.Probe.BeforeBegin = null;
            await RevokeOperationAccess(scenario, "permission");
        };
        await RejectUndo(owner, path, undo, 401, "unauthenticated");
        Assert.Null(scenario.Probe.BeforeBegin);
        using var restricted = scenario.NewClient();
        await LoginAsEditor(restricted);
        restricted.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(restricted));
        await RejectUndo(restricted, path, undo, 403, "forbidden");
        using var denied = await restricted.GetAsync(OperationsPath + undo.OperationId);
        await CheckProblem(denied, 403, "forbidden");
        await CheckUndoCounts(scenario, 2, 9);
    }

    [Theory]
    [InlineData("save")]
    [InlineData("commit")]
    [InlineData("expiry")]
    public async Task AvailabilityUndoRollbackPreservesOriginal(string point)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var input = await PrepareStock(scenario, true, true);
        var original = await ConfirmBatch(client, input, 9);
        var undo = new AvailabilityUndoInput(Guid.NewGuid(), scenario.RevisionId);
        var saved = false;
        scenario.Probe.AfterSave = async db =>
        {
            scenario.Probe.AfterSave = null;
            Assert.True(await db.Set<StockBatch>().AnyAsync(b => b.ReversesBatchId != null));
            Assert.Equal(5, await db.Set<StockChange>().CountAsync());
            Assert.True(await db.Set<Operation>().AnyAsync(o => o.OperationId == undo.OperationId));
            var staged = await db.Set<Stock>().AsNoTracking().ToDictionaryAsync(s => s.ProductId);
            Assert.Equal(3, staged.Count);
            Assert.All(staged.Values, s => Assert.Equal(StockStatus.Available, s.Status));
            Assert.Equal(3, staged[MenuData.First].StockVersion);
            Assert.Equal(2, staged[MenuData.Second].StockVersion);
            saved = true;
            if (point == "save") throw new IOException();
            if (point == "expiry") ticketClock.Now = ticketClock.Now.AddHours(8);
        };
        if (point == "commit") scenario.Probe.BeforeCommit = () => throw new IOException();
        await RejectUndo(client, UndoPath(original), undo, point == "expiry" ? 401 : 503,
            point == "expiry" ? "unauthenticated" : "authentication_unavailable");
        Assert.True(saved);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await CheckBatchHistory(db, input, original);
        Assert.Equal(2, await db.Set<StockBatch>().CountAsync());
        Assert.Equal(3, await db.Set<StockChange>().CountAsync());
        var stock = await db.Set<Stock>().ToDictionaryAsync(s => s.ProductId);
        Assert.Equal(3, stock.Count);
        Assert.Equal(StockStatus.SoldOut, stock[MenuData.First].Status);
        Assert.Equal(StockStatus.SoldOut, stock[MenuData.Second].Status);
        var hidden = Assert.Single(stock.Values, s => s.ProductId != MenuData.First && s.ProductId != MenuData.Second);
        Assert.Equal(StockStatus.Available, hidden.Status);
        Assert.Equal(0, hidden.StockVersion);
        Assert.Equal(2, stock[MenuData.First].StockVersion);
        Assert.Equal(1, stock[MenuData.Second].StockVersion);
        await CheckUndoCounts(scenario, 2, 9);
        if (point == "expiry") return;
        using var missing = await client.GetAsync(OperationsPath + undo.OperationId);
        await CheckProblem(missing, 404, "not_found");
        var result = await ConfirmUndo(client, UndoPath(original), undo);
        Assert.Equal(10, result.GetProperty("sequence").GetInt64());
    }
}
