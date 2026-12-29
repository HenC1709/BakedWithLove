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
    public static IEnumerable<object[]> RestoreRevocations()
    {
        foreach (var method in new[] { "session", "stamp", "inactive", "edit", "publish" })
            foreach (var order in new[] { "beforeNew", "beforeReceipts", "writerFirst", "replayFirst", "readFirst" })
            {
                if (method == "publish" && order == "beforeNew") continue;
                yield return [method, order];
            }
        yield return ["expiry", "readFirst"];
        yield return ["expiry", "replayFirst"];
    }

    private static async Task CheckRestoreDenied(HttpResponseMessage response)
    {
        await CheckProblem(response, 401, "unauthenticated");
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("draftId", body);
        Assert.DoesNotContain("baseRevisionId", body);
        Assert.DoesNotContain("result", body);
    }

    [Theory]
    [MemberData(nameof(RestoreRevocations))]
    public async Task RestoreRaceRevocationOrdersWriterReplayAndLookup(string method, string order)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var source = await PrepareRestoration(scenario);
        var client = scenario.Client;
        Task<HttpResponseMessage> Send() => RestoreDraft(client, scenario.Id, source);
        Task<HttpResponseMessage> Read() => client.GetAsync(scenario.Path);
        JsonElement? original = order is "beforeReceipts" or "replayFirst" or "readFirst"
            ? await ConfirmRestore(scenario, source, scenario.RevisionId) : null;

        var revokeFirst = order is "beforeNew" or "beforeReceipts";
        var remaining = order == "beforeReceipts" ? 2 : 1;
        async Task Pause()
        {
            if (Interlocked.Decrement(ref remaining) == 0) scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(20));
        }
        var receipt = new MenuBarrier { PauseBefore = "FROM \"Operations\"" };
        if (revokeFirst) scenario.Probe.BeforeBegin = Pause;
        else if (order == "writerFirst") scenario.Probe.BeforeCommit = Pause;
        else scenario.Probe.ReadBarrier = receipt;
        var pending = order == "readFirst" ? Read() : Send();
        var lookup = order == "beforeReceipts" ? Read() : null;
        var paused = order is "replayFirst" or "readFirst" ? receipt.Paused : scenario.FirstSaved;
        await paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
        scenario.Probe.BeforeBegin = null;
        Task revoke = Task.CompletedTask;
        try
        {
            if (method == "expiry") ticketClock.Now = ticketClock.Now.AddHours(8);
            else
            {
                scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
                revoke = Task.Run(() => RevokeOperationAccess(scenario, method is "edit" or "publish" ? "permission" : method, method));
                if (revokeFirst) await revoke;
                else
                {
                    await scenario.WaitForSecondWriter();
                    Assert.False(revoke.IsCompleted);
                }
            }
        }
        finally
        {
            receipt.Resume.TrySetResult();
            scenario.Release.TrySetResult();
        }
        using var response = await pending;
        await revoke;
        if (revokeFirst || method == "expiry")
        {
            await CheckRestoreDenied(response);
            if (lookup != null)
            {
                using var blocked = await lookup;
                await CheckRestoreDenied(blocked);
            }
        }
        else
        {
            if (order == "readFirst")
                Assert.Equal(original!.Value.GetRawText(), (await DraftBody(response)).GetProperty("result").GetRawText());
            else
            {
                var result = await DraftBody(response, HttpStatusCode.Created);
                if (original != null) Assert.Equal(original.Value.GetRawText(), result.GetRawText());
                original = result;
            }
            using var retry = await Send();
            await CheckRestoreDenied(retry);
        }
        using var denied = await Read();
        await CheckRestoreDenied(denied);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(7, state.Sequence);
        Assert.Equal(scenario.RevisionId, state.PublishedRevisionId);
        var row = await db.Set<Operation>().SingleOrDefaultAsync(o => o.OperationId == scenario.Id);
        var draft = await db.Set<Revision>().SingleOrDefaultAsync(r => r.PublishedAtUtc == null);
        Assert.Equal(order == "beforeNew" ? 1 : 2, await db.Set<Operation>().CountAsync());
        if (order == "beforeNew")
        {
            Assert.Null(state.DraftRevisionId);
            Assert.Null(row);
            Assert.Null(draft);
            return;
        }
        Assert.NotNull(row);
        Assert.NotNull(draft);
        Assert.Equal("draft.restore", row.Kind);
        Assert.Equal(Account, row.AuthorId);
        Assert.Equal(original!.Value.GetRawText(), row.ResultJson);
        Assert.Equal(original.Value.GetProperty("draftId").GetGuid(), draft.Id);
        Assert.Equal(state.DraftRevisionId, draft.Id);
        Assert.Equal(source, draft.RestoredFromId);
        Assert.Equal(scenario.RevisionId, draft.BaseRevisionId);
        Assert.Equal(0, draft.DraftVersion);
    }
}
