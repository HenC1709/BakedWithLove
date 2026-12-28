using System.Net;
using System.Net.Http.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Scheduling;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task DraftRestoreRejectsInvalidOrUnavailableSourcesWithoutReceipt()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var source = await HistoricalSource(scenario);
        var prior = await ReadEditedDraft(scenario);
        using var active = await RestoreDraft(client, scenario.Id, source);
        await CheckProblem(active, 409, "draft_conflict");
        Assert.Equal(prior.GetRawText(), (await ReadEditedDraft(scenario)).GetRawText());
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        state.DraftRevisionId = null;
        await db.SaveChangesAsync();
        foreach (var unavailable in new[] { scenario.DraftId, Guid.NewGuid() })
        {
            using var response = await RestoreDraft(client, scenario.Id, unavailable);
            await CheckProblem(response, 404, "not_found");
        }
        using var current = await RestoreDraft(client, scenario.Id, scenario.RevisionId);
        await CheckProblem(current, 409, "revision_conflict");
        foreach (var value in new object[] { Guid.Empty, "invalid", 1, false, new { } })
        {
            using var invalid = await client.PostAsJsonAsync(DraftPath, new { operationId = scenario.Id, sourceRevisionId = value });
            await CheckProblem(invalid, 400, "invalid_request");
        }
        using var extra = await client.PostAsJsonAsync(DraftPath, new { operationId = scenario.Id, sourceRevisionId = source, draftVersion = 0 });
        await CheckProblem(extra, 400, "invalid_request");
        await scenario.AssertRows(0, 7);
        Assert.Equal(3, await db.Set<Revision>().CountAsync());
        Assert.Null((await db.Set<SiteState>().AsNoTracking().SingleAsync()).DraftRevisionId);
    }

    [Theory]
    [InlineData("schedule")]
    [InlineData("stock")]
    [InlineData("price")]
    [InlineData("photo")]
    [InlineData("empty")]
    public async Task DraftRestoreRejectsInconsistentHistoryWithoutRepair(string defect)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        state.DraftRevisionId = null;
        await db.SaveChangesAsync();
        var source = scenario.DraftId;
        var entries = db.Set<ProductEntryRow>().Where(e => e.RevisionId == source);
        var week = db.Set<WeeklyDay>().Where(d => EF.Property<Guid>(d, "RevisionId") == source);
        var photo = Guid.NewGuid();
        if (defect == "photo")
        {
            db.Add(new Photo(photo, "unvalidated", "webp", 100, 100, 500, false));
            await db.SaveChangesAsync();
        }
        var affected = defect switch
        {
            "photo" => await entries.Where(e => e.ProductId == MenuData.First).ExecuteUpdateAsync(s => s.SetProperty(e => e.PhotoId, photo)),
            "schedule" => await week.Where(d => d.Weekday == DayOfWeek.Friday).ExecuteDeleteAsync(),
            "stock" => await db.Set<Stock>().Where(s => s.ProductId == MenuData.First).ExecuteDeleteAsync(),
            "price" => await entries.Where(e => e.ProductId == MenuData.First).ExecuteUpdateAsync(s => s.SetProperty(e => e.PriceCop, (int?)null)),
            "empty" => await entries.ExecuteDeleteAsync(),
            _ => throw new ArgumentException(defect)
        };
        Assert.Equal(defect == "empty" ? 3 : 1, affected);
        var row = await db.Set<Revision>().SingleAsync(r => r.Id == source);
        row.PublishedAtUtc = row.CreatedAtUtc.AddHours(1);
        await db.SaveChangesAsync();
        using var rejected = await RestoreDraft(scenario.Client, scenario.Id, source);
        await CheckProblem(rejected, 503, "publication_unavailable");
        await scenario.AssertRows(0, 7);
        Assert.Equal(3, await db.Set<Revision>().CountAsync());
        Assert.Null((await db.Set<SiteState>().AsNoTracking().SingleAsync()).DraftRevisionId);
        Assert.Equal(defect == "stock" ? 2 : 3, await db.Set<Stock>().CountAsync());
        Assert.Equal(defect == "schedule" ? 6 : 7, await week.CountAsync());
        Assert.Equal(defect == "empty" ? 0 : 3, await entries.CountAsync());
        if (defect == "price") Assert.True(await entries.AnyAsync(e => e.PriceCop == null));
        if (defect == "photo") Assert.True(await entries.AnyAsync(e => e.PhotoId == photo));
        await VerifyGuards(db);
    }

    [Fact]
    public async Task DraftRestoreSeparatesKeysAndKeepsMarkersAfterExpiry()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var source = await PrepareRestoration(scenario);
        var result = await ConfirmRestore(scenario, source, scenario.RevisionId);
        await CheckRestoreReceipt(scenario, source, result);
        using var different = await RestoreDraft(client, scenario.Id, Guid.NewGuid());
        await CheckProblem(different, 409, "operation_conflict");
        using var ordinary = await SendDraft(scenario, false);
        await CheckProblem(ordinary, 409, "operation_conflict");
        using var discard = await client.PostAsJsonAsync(DiscardPath, new
        {
            operationId = Guid.NewGuid(),
            draftId = result.GetProperty("draftId").GetGuid(),
            draftVersion = 0
        });
        Assert.Equal(HttpStatusCode.NoContent, discard.StatusCode);
        var key = Guid.NewGuid();
        using var created = await SendDraft(scenario, false, key);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var changed = await RestoreDraft(client, key, source);
        await CheckProblem(changed, 409, "operation_conflict");
        await CheckRestoreReceipt(scenario, source, result);
        scenario.Advance(TimeSpan.FromDays(7));
        using var expired = await client.GetAsync(scenario.Path);
        await CheckProblem(expired, 404, "not_found");
        using var reuse = await RestoreDraft(client, scenario.Id, source);
        await CheckProblem(reuse, 409, "operation_conflict");
        Assert.Equal(4, await scenario.Sweep());
        using var cleaned = await RestoreDraft(client, scenario.Id, source);
        await CheckProblem(cleaned, 409, "operation_conflict");
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.Equal(4, await db.Set<Operation>().CountAsync(o => o.ClearedAtUtc != null && o.ResultJson == null));
        Assert.Equal(3, await db.Set<Revision>().CountAsync());
        var active = await db.Set<Revision>().SingleAsync(r => r.PublishedAtUtc == null);
        Assert.Null(active.RestoredFromId);
        Assert.Equal(scenario.RevisionId, active.BaseRevisionId);
    }

    [Theory]
    [InlineData("save")]
    [InlineData("commit")]
    [InlineData("expiry")]
    public async Task DraftRestoreRollbackIsAtomic(string point)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var source = await PrepareRestoration(scenario);
        var saved = false;
        scenario.Probe.AfterSave = async db =>
        {
            scenario.Probe.AfterSave = null;
            Assert.NotNull(db.Database.CurrentTransaction);
            var draft = await db.Set<Revision>().AsNoTracking().SingleAsync(r => r.RestoredFromId == source);
            Assert.Equal(draft.Id, (await db.Set<SiteState>().AsNoTracking().SingleAsync()).DraftRevisionId);
            Assert.Equal(3, await db.Set<ProductEntryRow>().CountAsync(e => e.RevisionId == draft.Id));
            Assert.True(await db.Set<Operation>().AnyAsync(o => o.OperationId == scenario.Id && o.Kind == "draft.restore"));
            saved = true;
            if (point == "save") throw new IOException();
            if (point == "expiry") ticketClock.Now = ticketClock.Now.AddHours(8);
        };
        if (point == "commit") scenario.Probe.BeforeCommit = () => throw new IOException();
        using var failure = await RestoreDraft(scenario.Client, scenario.Id, source);
        Assert.True(saved);
        await CheckProblem(failure, point == "expiry" ? 401 : 503, point == "expiry" ? "unauthenticated" : "authentication_unavailable");
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().AsNoTracking().SingleAsync();
        Assert.Null(state.DraftRevisionId);
        Assert.Equal(scenario.RevisionId, state.PublishedRevisionId);
        Assert.Equal(7, state.Sequence);
        Assert.Equal(2, await db.Set<Revision>().CountAsync());
        Assert.Equal(6, await db.Set<ProductEntryRow>().CountAsync());
        Assert.Equal(14, await db.Set<WeeklyDay>().CountAsync());
        Assert.False(await db.Set<Operation>().AnyAsync(o => o.OperationId == scenario.Id));
        await VerifyGuards(db);
        if (point == "expiry") return;
        using var missing = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(missing, 404, "not_found");
        var result = await ConfirmRestore(scenario, source, scenario.RevisionId);
        await CheckRestoreReceipt(scenario, source, result);
        Assert.Equal(3, await db.Set<Revision>().CountAsync());
        Assert.Equal(1, await db.Set<Operation>().CountAsync(o => o.OperationId == scenario.Id));
    }
}
