using System.Net;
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
    private static string ExpectedDraft(OperationScenario scenario, long version = 3) =>
        JsonSerializer.Serialize(new { draftId = scenario.DraftId, draftVersion = version });

    private static DraftDecision.SaveProduct Replacement() => new(new DraftItem(
        new ProductEntry(MenuData.First, "Changed", "Desc", ProductCategory.Drinks, null,
            [TimeSlot.Midday, TimeSlot.Afternoon]), Visibility.Included, null));

    [Fact]
    public void DraftTransactionBoundaryExposesOnlyDetachedValues()
    {
        var invoke = typeof(OperationJournal.DraftChange).GetMethod("Invoke")!;
        Assert.Equal(typeof(DraftSnapshot), Assert.Single(invoke.GetParameters()).ParameterType);
        Assert.Equal(typeof(DraftDecision), invoke.ReturnType);
        Assert.Equal(new[] { typeof(Guid), typeof(Guid?), typeof(Guid?), typeof(long),
            typeof(IReadOnlyList<DraftItem>), typeof(BusinessSchedule) },
            typeof(DraftSnapshot).GetProperties().Select(p => p.PropertyType));
    }

    [Fact]
    public async Task DraftTransactionCreateRecordsAuthorAndReplaysOnce()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        scenario.DraftProbe = snapshot =>
        {
            Assert.Null(snapshot);
            return new DraftDecision.Create(BusinessSchedule.Regular());
        };
        using var created = await scenario.Post("draft.create");
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        scenario.DraftProbe = _ => throw new InvalidOperationException();
        using var replay = await scenario.Post("draft.create");
        Assert.Equal(HttpStatusCode.Created, replay.StatusCode);
        Assert.Equal(await created.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var revision = await db.Set<Revision>().SingleAsync();
        Assert.Equal((await db.Set<Operation>().SingleAsync()).AuthorId, revision.AuthorId);
        Assert.Equal(revision.Id, (await db.Set<SiteState>().SingleAsync()).DraftRevisionId);
        Assert.Equal(0, revision.DraftVersion);
        Assert.Equal(7, await db.Set<WeeklyDay>().CountAsync());
    }

    [Fact]
    public async Task DraftTransactionProductAndScheduleShareVersionAndPreserveHistory()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        scenario.DraftProbe = snapshot =>
        {
            Assert.Equal(scenario.RevisionId, snapshot!.BaseRevisionId);
            Assert.Equal(3, snapshot.DraftVersion);
            Assert.Equal("Private", snapshot.Items.Single(i => i.Product.ProductId == MenuData.First).Product.Name);
            return Replacement();
        };
        using var saved = await scenario.Post("product.replace", ExpectedDraft(scenario), batch: MenuData.First);
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        scenario.DraftProbe = snapshot =>
        {
            Assert.Equal(4, snapshot!.DraftVersion);
            Assert.Equal("Changed", snapshot.Items.Single(i => i.Product.ProductId == MenuData.First).Product.Name);
            var week = snapshot.Schedule.WeeklyHours.Select(d => d.Weekday == DayOfWeek.Monday
                ? new WeeklyDay(d.Weekday, "08:00", "10:00") : d);
            return new DraftDecision.SaveSchedule(new(week, "12:00", "16:00",
                [new("2026-12-24", true), new("2026-12-25", true)]));
        };
        using var stale = await scenario.Post("schedule.replace", ExpectedDraft(scenario), id: Guid.NewGuid());
        await CheckProblem(stale, 409, "draft_conflict");
        using var hours = await scenario.Post("schedule.replace", ExpectedDraft(scenario, 4), id: Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, hours.StatusCode);
        scenario.DraftProbe = snapshot =>
        {
            Assert.Equal("08:00", snapshot!.Schedule.WeeklyHours.Single(d => d.Weekday == DayOfWeek.Monday).Opens);
            Assert.Equal(new TimeOnly(12, 0), snapshot.Schedule.MiddayStarts);
            return new DraftDecision.SaveSchedule(BusinessSchedule.Regular([new("2026-12-25", false, "09:00", "10:00")]));
        };
        using var revised = await scenario.Post("schedule.replace", ExpectedDraft(scenario, 5), id: Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, revised.StatusCode);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(7, state.Sequence);
        Assert.Equal(scenario.RevisionId, state.PublishedRevisionId);
        Assert.Equal(6, (await db.Set<Revision>().SingleAsync(r => r.Id == scenario.DraftId)).DraftVersion);
        Assert.Equal(3, await db.Set<Operation>().CountAsync());
        Assert.Equal("09:00", (await db.Set<SpecialDay>().SingleAsync()).Opens);
        var entries = await db.Set<ProductEntryRow>().Where(e => e.ProductId == MenuData.First).ToListAsync();
        Assert.Equal(3, entries.Count);
        Assert.All(entries.Where(e => e.RevisionId != scenario.DraftId), e => Assert.Equal(MenuData.PhotoId, e.PhotoId));
        Assert.Null(entries.Single(e => e.RevisionId == scenario.DraftId).PriceCop);
        var slots = await db.Set<ProductSlot>().Where(s => s.ProductId == MenuData.First).ToListAsync();
        Assert.Equal(6, slots.Count);
        Assert.Equal(scenario.DraftId, slots.Single(s => s.Slot == TimeSlot.Afternoon).RevisionId);
        Assert.Equal(StockStatus.SoldOut, (await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First)).Status);
    }

    [Fact]
    public async Task DraftTransactionDiscardAndCloneOnlyAffectPrivateGraph()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        scenario.DraftProbe = _ => new DraftDecision.Discard();
        using var discarded = await scenario.Post("draft.discard", ExpectedDraft(scenario));
        Assert.Equal(HttpStatusCode.NoContent, discarded.StatusCode);
        scenario.DraftProbe = source =>
        {
            Assert.Equal(scenario.RevisionId, source!.Id);
            Assert.Equal("A", source.Items.Single(i => i.Product.ProductId == MenuData.First).Product.Name);
            return new DraftDecision.Create();
        };
        using var cloned = await scenario.Post("draft.create", id: Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Created, cloned.StatusCode);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.False(await db.Set<Revision>().AnyAsync(r => r.Id == scenario.DraftId));
        Assert.Equal(scenario.RevisionId, (await db.Set<Revision>().SingleAsync(r => r.Id == state.DraftRevisionId)).BaseRevisionId);
        Assert.Equal(3, await db.Set<Product>().CountAsync());
        Assert.Equal(9, await db.Set<ProductEntryRow>().CountAsync());
        Assert.Equal(21, await db.Set<WeeklyDay>().CountAsync());
        Assert.Equal(3, await db.Set<ProductEntryRow>().CountAsync(e => e.PhotoId == MenuData.PhotoId));
        Assert.Equal(2, await db.Set<Operation>().CountAsync());
        Assert.Equal(7, state.Sequence);
    }

    [Fact]
    public async Task DraftTransactionRejectionDoesNotConsumeKeyOrCreateStock()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        var product = new ProductEntry(Guid.NewGuid(), "New", "Desc", ProductCategory.Drinks, null, [TimeSlot.Morning]);
        scenario.DraftProbe = _ => new DraftDecision.Reject(DraftError.InvalidProduct,
            new() { ["product.name"] = ["Inválido"] });
        using var rejected = await scenario.Post("product.create", ExpectedDraft(scenario));
        await CheckProblem(rejected, 422, "invalid_product");
        Assert.Contains("product.name", await rejected.Content.ReadAsStringAsync());
        await scenario.AssertRows(0, 7);
        scenario.DraftProbe = _ => new DraftDecision.SaveProduct(new(product, Visibility.Included, StockStatus.SoldOut));
        using var saved = await scenario.Post("product.create", ExpectedDraft(scenario));
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.False(await db.Set<Stock>().AnyAsync(s => s.ProductId == product.ProductId));
        var item = await db.Set<ProductEntryRow>().SingleAsync(e => e.ProductId == product.ProductId);
        Assert.Equal(StockStatus.SoldOut, item.InitialAvailability);
        Assert.Equal(scenario.DraftId, item.RevisionId);
        Assert.Equal(1, await db.Set<Operation>().CountAsync());
    }

    [Fact]
    public async Task DraftTransactionSnapshotSeesCommitImmediatelyBeforeReservation()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        scenario.Probe.BeforeBegin = async () =>
        {
            scenario.Probe.BeforeBegin = null;
            await using var scope = scenario.App.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync();
            await db.Set<Revision>().Where(r => r.Id == scenario.DraftId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.DraftVersion, 4L).SetProperty(r => r.MiddayStarts, 720));
            await db.Set<ProductEntryRow>().Where(e => e.RevisionId == scenario.DraftId && e.ProductId == MenuData.First)
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.Name, "Other device"));
            await transaction.CommitAsync();
        };
        scenario.DraftProbe = snapshot =>
        {
            Assert.Equal(4, snapshot!.DraftVersion);
            Assert.Equal(new TimeOnly(12, 0), snapshot.Schedule.MiddayStarts);
            Assert.Equal("Other device", snapshot.Items.Single(i => i.Product.ProductId == MenuData.First).Product.Name);
            return new DraftDecision.Reject(DraftError.InvalidSchedule);
        };
        using var response = await scenario.Post("schedule.replace", ExpectedDraft(scenario, 4));
        await CheckProblem(response, 422, "invalid_schedule");
        await scenario.AssertRows(0, 7);
    }

    [Fact]
    public async Task DraftTransactionCannotDiscardThroughEditOrChangeRealStock()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        scenario.DraftProbe = _ => new DraftDecision.Discard();
        using var wrong = await scenario.Post("product.replace", ExpectedDraft(scenario), batch: MenuData.First);
        await CheckProblem(wrong, 400, "invalid_request");
        scenario.DraftProbe = _ => new DraftDecision.SaveProduct(Replacement().Item with
        {
            InitialAvailability = StockStatus.Available
        });
        using var stock = await scenario.Post("product.replace", ExpectedDraft(scenario), batch: MenuData.First);
        await CheckProblem(stock, 422, "invalid_product");
        await scenario.AssertRows(0, 7);
    }

    [Fact]
    public async Task DraftTransactionIncompleteWeekNeverReachesDelegate()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await db.Set<WeeklyDay>().Where(d => EF.Property<Guid>(d, "RevisionId") == scenario.DraftId
            && d.Weekday == DayOfWeek.Friday).ExecuteDeleteAsync();
        scenario.DraftProbe = _ => throw new InvalidOperationException();
        using var response = await scenario.Post("schedule.replace", ExpectedDraft(scenario));
        await CheckProblem(response, 503, "authentication_unavailable");
        await scenario.AssertRows(0, 7);
    }

    [Theory]
    [InlineData("draft.discard")]
    [InlineData("product.replace")]
    public async Task DraftTransactionPendingWritesInvisibleAndRolledBack(string kind)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        scenario.DraftProbe = _ => kind == "draft.discard" ? new DraftDecision.Discard() : Replacement();
        async Task Original()
        {
            await using var scope = scenario.App.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
            Assert.Equal(scenario.DraftId, (await db.Set<SiteState>().SingleAsync()).DraftRevisionId);
            Assert.Equal(3, (await db.Set<Revision>().SingleAsync(r => r.Id == scenario.DraftId)).DraftVersion);
            Assert.Equal("Private", (await db.Set<ProductEntryRow>().SingleAsync(e =>
                e.RevisionId == scenario.DraftId && e.ProductId == MenuData.First)).Name);
            Assert.Equal(0, await db.Set<Operation>().CountAsync());
        }
        var reached = false;
        scenario.Probe.BeforeCommit = async () =>
        {
            await Original();
            reached = true;
            throw new IOException("Interrupción sintética.");
        };
        using var response = await scenario.Post(kind, ExpectedDraft(scenario), batch: MenuData.First);
        await CheckProblem(response, 503, "authentication_unavailable");
        Assert.True(reached);
        await Original();
    }
}
