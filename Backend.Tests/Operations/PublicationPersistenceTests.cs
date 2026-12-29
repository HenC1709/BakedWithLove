using System.Net;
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
    [Fact]
    public void PublicationBoundaryAcceptsOnlyReviewedValuesAndSessionContext()
    {
        var method = typeof(OperationJournal).GetMethod("PublishAsync",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Assert.Equal(new[] { typeof(Microsoft.AspNetCore.Http.HttpContext), typeof(Guid), typeof(Guid),
            typeof(long), typeof(Guid?) }, method.GetParameters().Select(p => p.ParameterType));
    }

    [Fact]
    public async Task PublicationPreservesLaterStockAndOnlyInitializesNewProduct()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var add = EditBody(scenario, AddProduct);
        add["product"]!["priceCop"] = 100;
        using var created = await SendEdit(scenario.Client, AddProduct, add);
        var newId = (await DraftBody(created, HttpStatusCode.Created)).GetProperty("productId").GetGuid();
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var stock = await db.Set<Stock>().SingleAsync(s => s.ProductId == MenuData.First);
        stock.Change(StockStatus.Available, 0);
        (await db.Set<SiteState>().SingleAsync()).Sequence = 8;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var key = Guid.NewGuid();
        scenario.Probe.BeforeCommit = () => throw new IOException("Fallo de publicación posterior.");
        var interrupted = await Publish(scenario, key, scenario.DraftId, 4, scenario.RevisionId);
        Assert.Equal(503, interrupted.Status);
        var prior = await db.Set<SiteState>().AsNoTracking().SingleAsync();
        Assert.Equal(8, prior.Sequence);
        Assert.Equal(scenario.RevisionId, prior.PublishedRevisionId);
        Assert.Equal(scenario.DraftId, prior.DraftRevisionId);
        Assert.False(await db.Set<Stock>().AnyAsync(s => s.ProductId == newId));
        Assert.Equal(1, (await db.Set<Stock>().AsNoTracking().SingleAsync(s => s.ProductId == MenuData.First)).StockVersion);
        Assert.Equal(StockStatus.SoldOut, (await db.Set<ProductEntryRow>().AsNoTracking()
            .SingleAsync(e => e.ProductId == newId)).InitialAvailability);
        Assert.False(await db.Set<Operation>().AnyAsync(o => o.OperationId == key));
        var result = await Publish(scenario, key, scenario.DraftId, 4, scenario.RevisionId);
        Assert.Equal(201, result.Status);
        Assert.Equal(9, JsonSerializer.Deserialize<JsonElement>(result.Body).GetProperty("sequence").GetInt64());
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(9, state.Sequence);
        Assert.Equal(scenario.DraftId, state.PublishedRevisionId);
        Assert.Null(state.DraftRevisionId);
        var sealedDraft = await db.Set<Revision>().SingleAsync(r => r.Id == scenario.DraftId);
        Assert.Equal(scenario.RevisionId, sealedDraft.BaseRevisionId);
        Assert.Equal(4, sealedDraft.DraftVersion);
        Assert.Equal(3, await db.Set<Revision>().CountAsync(r => r.PublishedAtUtc != null));
        var allStock = await db.Set<Stock>().ToDictionaryAsync(s => s.ProductId);
        Assert.Equal(4, allStock.Count);
        Assert.Equal(1, allStock[MenuData.First].StockVersion);
        Assert.Equal(StockStatus.Available, allStock[MenuData.First].Status);
        Assert.Equal(0, allStock[newId].StockVersion);
        Assert.Equal(StockStatus.SoldOut, allStock[newId].Status);
        Assert.False(await db.Set<ProductEntryRow>().AnyAsync(e => e.InitialAvailability != null));
        var entries = await db.Set<ProductEntryRow>().Where(e => e.ProductId == MenuData.First).ToListAsync();
        Assert.Equal(3, entries.Count);
        Assert.All(entries, e => Assert.Equal(MenuData.PhotoId, e.PhotoId));
        Assert.Equal("A", entries.Single(e => e.RevisionId == scenario.RevisionId).Name);
        Assert.Equal("Private", entries.Single(e => e.RevisionId == scenario.DraftId).Name);
        Assert.Contains(entries, e => e.Name == "History");
        Assert.Equal(2, await db.Set<Operation>().CountAsync());

        using var cloned = await SendDraft(scenario, false, Guid.NewGuid());
        var cloneId = (await DraftBody(cloned, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        var unchanged = await Publish(scenario, Guid.NewGuid(), cloneId, 0, scenario.DraftId);
        Assert.Equal(422, unchanged.Status);
        Assert.Equal(result, await Publish(scenario, key, scenario.DraftId, 4, scenario.RevisionId));
        db.ChangeTracker.Clear();
        var current = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(9, current.Sequence);
        Assert.Equal(cloneId, current.DraftRevisionId);
        Assert.Equal(scenario.DraftId, current.PublishedRevisionId);
        Assert.Equal(3, await db.Set<Operation>().CountAsync());
        await VerifyGuards(db);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task PublicationRollsBackEachPersistenceStage(int failAt)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true, publisher: true);
        var draft = await SeedPublication(scenario);
        var stage = 0;
        DbContext? writer = null;
        scenario.Probe.AfterSave = async db =>
        {
            stage++;
            writer ??= db;
            Assert.Same(writer, db);
            Assert.NotNull(db.Database.CurrentTransaction);
            var state = await db.Set<SiteState>().AsNoTracking().SingleAsync();
            Assert.Null(state.DraftRevisionId);
            Assert.Equal(0, state.Sequence);
            Assert.Equal(stage == 3 ? draft.Id : (Guid?)null, state.PublishedRevisionId);
            var row = await db.Set<Revision>().AsNoTracking().SingleAsync();
            Assert.Equal(stage >= 2, row.PublishedAtUtc.HasValue);
            Assert.Equal(stage >= 2 ? Account : "inactive-id", row.AuthorId);
            Assert.Null((await db.Set<ProductEntryRow>().AsNoTracking().SingleAsync()).InitialAvailability);
            Assert.Equal(1, await db.Set<Stock>().CountAsync());
            Assert.Equal(stage == 3 ? 1 : 0, await db.Set<Operation>().CountAsync());
            if (stage == failAt) throw new IOException("Interrupción tras guardado.");
        };
        scenario.Probe.BeforeCommit = async () =>
        {
            stage++;
            Assert.NotNull(writer);
            Assert.Equal(1, (await writer.Set<SiteState>().AsNoTracking().SingleAsync()).Sequence);
            await using var scope = scenario.App.Services.CreateAsyncScope();
            var external = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
            Assert.Equal(draft.Id, (await external.Set<SiteState>().SingleAsync()).DraftRevisionId);
            Assert.False(await external.Set<Stock>().AnyAsync());
            Assert.False(await external.Set<Operation>().AnyAsync());
            throw new IOException("Interrupción antes de confirmar.");
        };
        var failed = await Publish(scenario, scenario.Id, draft.Id, 1, null);
        Assert.Equal(503, failed.Status);
        Assert.Equal(failAt, stage);
        scenario.Probe.AfterSave = null;
        scenario.Probe.BeforeCommit = null;
        await using var check = scenario.App.Services.CreateAsyncScope();
        var db = check.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(draft.Id, state.DraftRevisionId);
        Assert.Null(state.PublishedRevisionId);
        Assert.Equal(0, state.Sequence);
        var row = await db.Set<Revision>().SingleAsync();
        Assert.Null(row.PublishedAtUtc);
        Assert.Equal(1, row.DraftVersion);
        Assert.Equal("inactive-id", row.AuthorId);
        Assert.Equal(StockStatus.SoldOut, (await db.Set<ProductEntryRow>().SingleAsync()).InitialAvailability);
        Assert.False(await db.Set<Stock>().AnyAsync());
        Assert.False(await db.Set<Operation>().AnyAsync());
        await VerifyGuards(db);
        var retry = await Publish(scenario, scenario.Id, draft.Id, 1, null);
        Assert.Equal(201, retry.Status);
        Assert.Equal(1, await db.Set<Operation>().CountAsync());
        Assert.Equal(1, await db.Set<Stock>().CountAsync());
        Assert.Equal(1, (await db.Set<SiteState>().AsNoTracking().SingleAsync()).Sequence);
    }
}
