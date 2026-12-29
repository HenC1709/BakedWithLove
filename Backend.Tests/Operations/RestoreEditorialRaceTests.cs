using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private async Task<HttpClient> RestoreDevice(OperationScenario scenario)
    {
        var device = scenario.NewClient();
        await LoginAsEditor(device);
        device.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(device));
        return device;
    }

    private static async Task<(HttpResponseMessage Left, HttpResponseMessage Right)> OrderRestoreRequests(
        OperationScenario scenario, bool leftFirst, Func<Task<HttpResponseMessage>> left,
        Func<Task<HttpResponseMessage>> right, bool firstRejects = false)
    {
        async Task Hold()
        {
            scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(20));
        }
        if (firstRejects) scenario.Probe.AfterBegin = Hold;
        else scenario.Probe.BeforeCommit = Hold;
        var first = leftFirst ? left() : right();
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var second = leftFirst ? right() : left();
        try
        {
            await scenario.WaitForSecondWriter();
            Assert.False(first.IsCompleted);
            Assert.False(second.IsCompleted);
        }
        finally { scenario.Release.TrySetResult(); }
        var responses = await Task.WhenAll(first, second);
        return leftFirst ? (responses[0], responses[1]) : (responses[1], responses[0]);
    }

    [Theory]
    [InlineData("create", true)]
    [InlineData("create", false)]
    [InlineData("sharedCreate", true)]
    [InlineData("sharedCreate", false)]
    [InlineData("otherSource", true)]
    [InlineData("otherSource", false)]
    [InlineData("sharedSource", true)]
    [InlineData("sharedSource", false)]
    [InlineData("equivalent", true)]
    public async Task RestoreRaceOnlyOneDraftAndReceipt(string mode, bool restoreFirst)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var other = await RestoreDevice(scenario);
        var client = scenario.Client;
        var source = await HistoricalSource(scenario);
        var published = ReviewedPublication(Guid.NewGuid(), await Preview(client));
        using var sealedDraft = await client.PostAsJsonAsync(Publications, published);
        Assert.Equal(HttpStatusCode.Created, sealedDraft.StatusCode);
        var history = await ReadHistory(client);
        var ordinary = mode is "create" or "sharedCreate";
        var shared = mode is "sharedCreate" or "sharedSource" or "equivalent";
        var key = shared ? scenario.Id : Guid.NewGuid();
        Task<HttpResponseMessage> Restore() => RestoreDraft(client, scenario.Id, source);
        Task<HttpResponseMessage> Compete() => mode switch
        {
            "create" or "sharedCreate" => other.PostAsJsonAsync(DraftPath, new { operationId = key }),
            "equivalent" => other.PostAsJsonAsync(DraftPath, new
            {
                sourceRevisionId = source.ToString("D").ToUpperInvariant(),
                operationId = key
            }),
            _ => RestoreDraft(other, key, scenario.RevisionId)
        };

        var pair = await OrderRestoreRequests(scenario, restoreFirst, Restore, Compete);
        using var first = restoreFirst ? pair.Left : pair.Right;
        using var second = restoreFirst ? pair.Right : pair.Left;
        var result = await DraftBody(first, HttpStatusCode.Created);
        if (mode == "equivalent")
            Assert.Equal(result.GetRawText(), (await DraftBody(second, HttpStatusCode.Created)).GetRawText());
        else await CheckProblem(second, 409, shared ? "operation_conflict" : "draft_conflict");
        var winner = restoreFirst ? scenario.Id : key;
        await CheckStockLookup(client, winner, result);
        if (!shared) await CheckStockLookup(other, restoreFirst ? key : scenario.Id, null);
        using var replay = restoreFirst ? await Restore() : await Compete();
        Assert.Equal(result.GetRawText(), (await DraftBody(replay, HttpStatusCode.Created)).GetRawText());

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        var draft = await db.Set<Revision>().SingleAsync(r => r.PublishedAtUtc == null);
        Assert.Equal(4, await db.Set<Revision>().CountAsync());
        Assert.Equal(draft.Id, state.DraftRevisionId);
        Assert.Equal(draft.Id, result.GetProperty("draftId").GetGuid());
        Assert.Equal(0, draft.DraftVersion);
        Assert.Equal(8, state.Sequence);
        Assert.Equal(scenario.DraftId, state.PublishedRevisionId);
        Assert.Equal(state.PublishedRevisionId, draft.BaseRevisionId);
        Guid? expected = restoreFirst ? source : ordinary ? null : scenario.RevisionId;
        Assert.Equal(expected, draft.RestoredFromId);
        var entry = await db.Set<ProductEntryRow>().SingleAsync(e => e.RevisionId == draft.Id && e.ProductId == MenuData.First);
        Assert.Equal(restoreFirst ? "History" : ordinary ? "Private" : "A", entry.Name);
        Assert.Equal(MenuData.PhotoId, entry.PhotoId);
        Assert.Equal(2, await db.Set<Operation>().CountAsync());
        var receipt = await db.Set<Operation>().SingleAsync(o => o.OperationId == winner);
        Assert.Equal(expected.HasValue ? "draft.restore" : "draft.create", receipt.Kind);
        Assert.Equal(result.GetRawText(), receipt.ResultJson);
        Assert.Equal(history.GetRawText(), (await ReadHistory(client)).GetRawText());
    }

    [Theory]
    [InlineData("edit", true)]
    [InlineData("edit", false)]
    [InlineData("discard", true)]
    [InlineData("discard", false)]
    [InlineData("publish", true)]
    [InlineData("publish", false)]
    public async Task RestoreRaceActiveDraftFollowsCommittedOrder(string action, bool restoreFirst)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        using var other = await RestoreDevice(scenario);
        var source = await PrepareRestoration(scenario);
        var prior = await ConfirmRestore(scenario, source, scenario.RevisionId);
        var active = prior.GetProperty("draftId").GetGuid();
        var key = Guid.NewGuid();
        var review = ReviewedPublication(Guid.NewGuid(), await Preview(client));
        Task<HttpResponseMessage> Restore() => RestoreDraft(client, key, source);
        Task<HttpResponseMessage> Act() => action switch
        {
            "edit" => other.PatchAsJsonAsync(VisibilityPath(MenuData.First), new VisibilityInput(review.OperationId, active, 0, "retired")),
            "discard" => other.PostAsJsonAsync(DiscardPath, new { review.OperationId, draftId = active, draftVersion = 0 }),
            _ => other.PostAsJsonAsync(Publications, review)
        };

        var pair = await OrderRestoreRequests(scenario, restoreFirst, Restore, Act, firstRejects: restoreFirst);
        using var restore = pair.Left;
        using var change = pair.Right;
        Assert.Equal(action switch
        {
            "edit" => HttpStatusCode.OK,
            "discard" => HttpStatusCode.NoContent,
            _ => HttpStatusCode.Created
        }, change.StatusCode);
        var succeeds = !restoreFirst && action != "edit";
        var current = action == "publish" ? active : scenario.RevisionId;
        Guid? expected = action == "edit" ? active : null;
        if (succeeds)
        {
            var result = await DraftBody(restore, HttpStatusCode.Created);
            expected = result.GetProperty("draftId").GetGuid();
            Assert.NotEqual(active, expected);
            Assert.Equal(current, result.GetProperty("baseRevisionId").GetGuid());
            await CheckStockLookup(other, key, result);
        }
        else
        {
            await CheckProblem(restore, 409, "draft_conflict");
            await CheckStockLookup(client, key, null);
        }
        await CheckRestoreReceipt(scenario, source, prior);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(current, state.PublishedRevisionId);
        Assert.Equal(action == "publish" ? 8 : 7, state.Sequence);
        Assert.Equal(expected, state.DraftRevisionId);
        Assert.Equal(succeeds ? 4 : 3, await db.Set<Operation>().CountAsync());
        Assert.True(await db.Set<Operation>().AnyAsync(o => o.OperationId == review.OperationId));
        Assert.Equal(action == "publish" ? 3 : 2, await db.Set<Revision>().CountAsync(r => r.PublishedAtUtc != null));
        Assert.Equal(action != "discard", await db.Set<Revision>().AnyAsync(r => r.Id == active));
        var draft = await db.Set<Revision>().SingleOrDefaultAsync(r => r.PublishedAtUtc == null);
        Assert.Equal(expected, draft?.Id);
        if (draft != null)
        {
            Assert.Equal(source, draft.RestoredFromId);
            Assert.Equal(current, draft.BaseRevisionId);
            Assert.Equal(action == "edit" ? 1 : 0, draft.DraftVersion);
            var row = await db.Set<ProductEntryRow>().SingleAsync(e => e.RevisionId == draft.Id && e.ProductId == MenuData.First);
            Assert.Equal(action == "edit" ? Features.Publishing.Visibility.Retired : Features.Publishing.Visibility.Included, row.Visibility);
        }
        var historical = await db.Set<ProductEntryRow>().SingleAsync(e => e.RevisionId == source && e.ProductId == MenuData.First);
        Assert.Equal("History", historical.Name);
        Assert.Equal(MenuData.PhotoId, historical.PhotoId);
        Assert.Equal(Features.Publishing.Visibility.Included, historical.Visibility);
        await VerifyGuards(db);
    }
}
