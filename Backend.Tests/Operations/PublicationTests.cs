using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static async Task<(int Status, string Body)> Publish(OperationScenario scenario,
        Guid operationId, Guid draftId, long version, Guid? baseId)
    {
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Scheme = "https";
        context.Request.Path = "/api/admin/probe/publish";
        context.SetEndpoint(new Endpoint(null, EndpointMetadataCollection.Empty, "Prueba transaccional privada"));
        context.Request.Headers.Cookie = scenario.Cookies.GetCookieHeader(scenario.Client.BaseAddress!);
        await using var output = new MemoryStream();
        context.Response.Body = output;
        var journal = scope.ServiceProvider.GetRequiredService<OperationJournal>();
        var result = await journal.PublishAsync(context, operationId, draftId, version, baseId);
        await result.ExecuteAsync(context);
        return (context.Response.StatusCode, System.Text.Encoding.UTF8.GetString(output.ToArray()));
    }

    private static void AssertPublicationError((int Status, string Body) result, int status, string code)
    {
        Assert.Equal(status, result.Status);
        Assert.Equal(code, JsonSerializer.Deserialize<JsonElement>(result.Body).GetProperty("code").GetString());
    }

    private static async Task<MenuDraft> SeedPublication(OperationScenario scenario, bool empty = false, int? price = 0)
    {
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var draft = new MenuDraft();
        if (!empty)
        {
            db.Add(new Product(MenuData.First));
            db.Add(new Photo(MenuData.PhotoId, "synthetic-photo", "webp", 100, 100, 500, true));
            var product = new ProductEntry(MenuData.First, "Prueba", "Desc", ProductCategory.Drinks,
                price, [TimeSlot.Morning, TimeSlot.Midday])
            { PhotoId = MenuData.PhotoId, Alt = "Prueba" };
            draft.Save(new(product, Visibility.Included, StockStatus.SoldOut), 0, null);
        }
        db.AddDraft(draft, BusinessSchedule.Regular(), "inactive-id", new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        (await db.Set<SiteState>().SingleAsync()).DraftRevisionId = draft.Id;
        await db.SaveChangesAsync();
        return draft;
    }

    private static async Task VerifyGuards(BakedWithLoveDbContext db)
    {
        Assert.Equal(4, (await db.Database.GetAppliedMigrationsAsync()).Count());
        Assert.Equal(20, await db.Database.SqlQueryRaw<int>(
            "SELECT count(*) AS Value FROM sqlite_schema WHERE type='trigger' AND name GLOB 'guard_*'").SingleAsync());
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>(
            "SELECT count(*) AS Value FROM pragma_foreign_key_check").SingleAsync());
    }

    [Fact]
    public async Task PublicationFirstSealPreservesIdentityAndRejectsChanges()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true, publisher: true);
        var draft = await SeedPublication(scenario);
        var result = await Publish(scenario, scenario.Id, draft.Id, 1, null);
        Assert.Equal(201, result.Status);
        var receipt = JsonSerializer.Deserialize<JsonElement>(result.Body);
        Assert.Equal(draft.Id, receipt.GetProperty("revisionId").GetGuid());
        Assert.Equal(1, receipt.GetProperty("sequence").GetInt64());
        Assert.Equal(result, await Publish(scenario, scenario.Id, draft.Id, 1, null));
        AssertPublicationError(await Publish(scenario, scenario.Id, draft.Id, 2, null), 409, "operation_conflict");
        AssertPublicationError(await Publish(scenario, Guid.NewGuid(), draft.Id, 1, null), 409, "draft_conflict");

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await VerifyGuards(db);
        var row = await db.Set<Revision>().SingleAsync();
        Assert.Equal(draft.Id, row.Id);
        Assert.Equal(Account, row.AuthorId);
        Assert.NotNull(row.PublishedAtUtc);
        Assert.Equal(1, row.DraftVersion);
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(row.Id, state.PublishedRevisionId);
        Assert.Null(state.DraftRevisionId);
        Assert.Equal(1, state.Sequence);
        var stock = await db.Set<Stock>().SingleAsync();
        Assert.Equal(MenuData.First, stock.ProductId);
        Assert.Equal(StockStatus.SoldOut, stock.Status);
        Assert.Equal(0, stock.StockVersion);
        var entry = await db.Set<ProductEntryRow>().SingleAsync();
        Assert.Null(entry.InitialAvailability);
        Assert.Equal(MenuData.PhotoId, entry.PhotoId);
        Assert.Equal(2, await db.Set<ProductSlot>().CountAsync());
        var operation = await db.Set<Operation>().SingleAsync();
        Assert.Equal(result.Body, operation.ResultJson);
        Assert.Equal(Account, operation.AuthorId);
        Assert.Equal("publication.create", operation.Kind);
        Assert.Equal(scenario.Id, operation.OperationId);
        Assert.Equal(201, operation.StatusCode);
        await using var reader = scenario.App.Services.CreateAsyncScope();
        var publicDb = reader.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var visible = await publicDb.ReadPublicMenuAsync(TimeSlot.Morning, TimeProvider.System, default);
        Assert.Equal("soldOut", Assert.Single(visible.Products).Availability);
        var sealedRow = await Assert.ThrowsAsync<SqliteException>(() =>
            db.Set<Revision>().ExecuteUpdateAsync(s => s.SetProperty(r => r.DraftVersion, 9L)));
        Assert.Equal(1811, sealedRow.SqliteExtendedErrorCode);
        var sealedItem = await Assert.ThrowsAsync<SqliteException>(() =>
            db.Set<ProductEntryRow>().ExecuteDeleteAsync());
        Assert.Equal(1811, sealedItem.SqliteExtendedErrorCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublicationRejectsEmptyAndIncompleteDrafts(bool empty)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true, publisher: true);
        var draft = await SeedPublication(scenario, empty, null);
        var result = await Publish(scenario, scenario.Id, draft.Id, draft.DraftVersion, null);
        Assert.Equal(422, result.Status);
        if (!empty) AssertPublicationError(result, 422, "invalid_product");
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.Equal(draft.Id, (await db.Set<SiteState>().SingleAsync()).DraftRevisionId);
        Assert.Null((await db.Set<Revision>().SingleAsync()).PublishedAtUtc);
        Assert.Empty(await db.Set<Stock>().ToListAsync());
        await scenario.AssertRows(0, 0);
    }

    [Fact]
    public async Task PublicationRequiresPublishAndReviewedIdentityVersionAndBase()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        AssertPublicationError(await Publish(scenario, scenario.Id, Guid.NewGuid(), 3, scenario.RevisionId),
            409, "draft_conflict");
        AssertPublicationError(await Publish(scenario, scenario.Id, scenario.DraftId, 2, scenario.RevisionId),
            409, "draft_conflict");
        AssertPublicationError(await Publish(scenario, scenario.Id, scenario.DraftId, 3, null),
            409, "revision_conflict");
        await RevokeOperationAccess(scenario, "permission", "publish");
        AssertPublicationError(await Publish(scenario, scenario.Id, scenario.DraftId, 3, scenario.RevisionId),
            401, "unauthenticated");
        await scenario.AssertRows(0, 7);
    }

    [Fact]
    public async Task PublicationEditAloneCannotPublish()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true);
        var draft = await SeedPublication(scenario);
        AssertPublicationError(await Publish(scenario, scenario.Id, draft.Id, 1, null), 403, "forbidden");
        await scenario.AssertRows(0, 0);
    }
}
