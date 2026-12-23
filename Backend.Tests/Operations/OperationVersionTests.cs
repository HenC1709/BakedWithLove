using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task OperationTransactionSecondDeviceConflictsAndReplayKeepsHistoricalSequence()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        using var other = scenario.NewClient();
        await LoginAsEditor(other);
        other.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(other));
        var json = BatchInput(scenario);
        using var first = await scenario.Post("batch", json);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var original = await first.Content.ReadAsStringAsync();
        Assert.Equal(8, JsonSerializer.Deserialize<JsonElement>(original).GetProperty("sequence").GetInt64());

        // Simular nuevas versiones físicas en la base de prueba, sin un escritor comercial.
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await db.Set<Stock>().Where(s => s.ProductId == MenuData.First)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.StockVersion, 1));
        using var stale = await scenario.Post("batch", json, other, Guid.NewGuid());
        await CheckProblem(stale, 409, "stock_conflict");
        var problem = await stale.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(MenuData.First, Assert.Single(problem.GetProperty("conflictingProductIds").EnumerateArray()).GetGuid());
        using var wrongRevision = await scenario.Post("batch", BatchInput(scenario, revision: Guid.NewGuid()), other, Guid.NewGuid());
        await CheckProblem(wrongRevision, 409, "revision_conflict");
        await scenario.AssertRows(1, 8);

        using var newer = await scenario.Post("batch", BatchInput(scenario, 1), other, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Created, newer.StatusCode);
        using var replay = await scenario.Post("batch", json, other);
        Assert.Equal(original, await replay.Content.ReadAsStringAsync());
        using var incompatible = await scenario.Post("batch", BatchInput(scenario, 1));
        await CheckProblem(incompatible, 409, "operation_conflict");
        await scenario.AssertRows(2, 9);
    }

    [Fact]
    public async Task OperationTransactionDraftAndReviewedBaseUseIndependentVersions()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        string Draft(long version, Guid? reviewed) => JsonSerializer.Serialize(new
        {
            draftId = scenario.DraftId,
            draftVersion = version,
            baseRevisionId = reviewed
        });
        using var exists = await scenario.Post();
        await CheckProblem(exists, 409, "draft_conflict");
        using var stale = await scenario.Post("edit", Draft(2, scenario.RevisionId));
        await CheckProblem(stale, 409, "draft_conflict");
        using var unreviewed = await scenario.Post("publish", Draft(3, null));
        await CheckProblem(unreviewed, 409, "revision_conflict");
        using var wrongBase = await scenario.Post("publish", Draft(3, Guid.NewGuid()));
        await CheckProblem(wrongBase, 409, "revision_conflict");
        await scenario.AssertRows(0, 7);
        using var edit = await scenario.Post("edit", Draft(3, scenario.RevisionId));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        await scenario.AssertRows(1, 7);
        using var published = await scenario.Post("publish", Draft(3, scenario.RevisionId), id: Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Created, published.StatusCode);
        await scenario.AssertRows(2, 8);
    }

    [Fact]
    public async Task OperationTransactionUndoUsesRecordedVersionsAndRejectsRetiredOrDuplicateItems()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        var json = BatchInput(scenario);
        var duplicate = json.Replace(MenuData.Second.ToString(), MenuData.First.ToString());
        using var invalid = await scenario.Post("batch", duplicate, id: Guid.NewGuid());
        await CheckProblem(invalid, 422, "invalid_batch");

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var retired = await db.Set<ProductEntryRow>().Where(p => p.RevisionId == scenario.RevisionId &&
            p.Visibility == Features.Publishing.Visibility.Retired).Select(p => p.ProductId).SingleAsync();
        using var excluded = await scenario.Post("batch", json.Replace(MenuData.First.ToString(), retired.ToString()));
        await CheckProblem(excluded, 409, "stock_conflict");
        using var initial = await scenario.Post("batch", json);
        Assert.Equal(HttpStatusCode.Created, initial.StatusCode);
        var batch = (await initial.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("batchId").GetGuid();
        db.Add(new StockBatch(batch, Account, scenario.Id, scenario.RevisionId, 8, 100, null));
        db.Add(new StockChange(batch, MenuData.First, StockStatus.Available, StockStatus.SoldOut, 1));
        await db.SaveChangesAsync();
        var undo = JsonSerializer.Serialize(new { revisionId = scenario.RevisionId });
        using var conflict = await scenario.Post("undo", undo, id: Guid.NewGuid(), batch: batch);
        await CheckProblem(conflict, 409, "stock_conflict");
        await scenario.AssertRows(1, 8);
        await db.Set<Stock>().Where(s => s.ProductId == MenuData.First).ExecuteUpdateAsync(s => s.SetProperty(x => x.StockVersion, 1));
        using var accepted = await scenario.Post("undo", undo, id: Guid.NewGuid(), batch: batch);
        Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        await scenario.AssertRows(2, 9);
    }
}
