using System.Net;
using System.Net.Http.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    public static IEnumerable<object[]> AvailabilityRevocations()
    {
        foreach (var pair in VisibilityRevocations())
            foreach (var undo in new[] { false, true })
            {
                if (!undo && (string)pair[0] == "permission" && (string)pair[1] == "beforeNew") continue;
                yield return [pair[0], pair[1], undo];
            }
    }

    [Theory]
    [MemberData(nameof(AvailabilityRevocations))]
    public async Task AvailabilityRaceRevocationProtectsWritesAndReceipts(string method, string order, bool undo)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var client = scenario.Client;
        var batch = SingleBatch(scenario);
        var reversal = new AvailabilityUndoInput(Guid.NewGuid(), scenario.RevisionId);
        var key = undo ? reversal.OperationId : batch.OperationId;
        var path = undo ? UndoPath(await ConfirmBatch(client, batch, 8)) : BatchesPath;
        Task<HttpResponseMessage> Send() => undo ? client.PostAsJsonAsync(path, reversal) : client.PostAsJsonAsync(path, batch);
        Task<HttpResponseMessage> Read() => client.GetAsync(OperationsPath + key);
        string? confirmed = null;
        if (order is "beforeReceipts" or "replayFirst" or "readFirst")
        {
            using var initial = await Send();
            confirmed = (await DraftBody(initial, HttpStatusCode.Created)).GetRawText();
        }

        var revokeFirst = order is "beforeNew" or "beforeReceipts";
        var waiting = order == "beforeReceipts" ? 2 : 1;
        async Task Pause()
        {
            if (Interlocked.Decrement(ref waiting) == 0) scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(20));
        }
        var barrier = new MenuBarrier { PauseBefore = "FROM \"Operations\"" };
        if (revokeFirst) scenario.Probe.BeforeBegin = Pause;
        else if (order == "writerFirst") scenario.Probe.BeforeCommit = Pause;
        else scenario.Probe.ReadBarrier = barrier;
        var pending = order == "readFirst" ? Read() : Send();
        var lookup = order == "beforeReceipts" ? Read() : null;
        var paused = order is "replayFirst" or "readFirst" ? barrier.Paused : scenario.FirstSaved;
        await paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
        scenario.Probe.BeforeBegin = null;
        scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var revoke = Task.Run(() => RevokeOperationAccess(scenario, method));
        try
        {
            if (revokeFirst) await revoke;
            else
            {
                await scenario.WaitForSecondWriter();
                Assert.False(revoke.IsCompleted);
            }
        }
        finally
        {
            barrier.Resume.TrySetResult();
            scenario.Release.TrySetResult();
        }

        static async Task Denied(HttpResponseMessage response)
        {
            await CheckProblem(response, 401, "unauthenticated");
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("batchId", body);
            Assert.DoesNotContain("productId", body);
            Assert.DoesNotContain("result", body);
        }
        using var response = await pending;
        await revoke;
        if (revokeFirst)
        {
            await Denied(response);
            if (lookup != null)
            {
                using var blocked = await lookup;
                await Denied(blocked);
            }
        }
        else
        {
            if (order == "readFirst")
                Assert.Equal(confirmed, (await DraftBody(response)).GetProperty("result").GetRawText());
            else
            {
                var result = (await DraftBody(response, HttpStatusCode.Created)).GetRawText();
                if (confirmed != null) Assert.Equal(confirmed, result);
                confirmed = result;
            }
            using var retry = await Send();
            await Denied(retry);
        }
        using var denied = await Read();
        await Denied(denied);
        var count = (undo ? 1 : 0) + (order == "beforeNew" ? 0 : 1);
        await CheckStockAudit(scenario, 7 + count, count, count);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var receipt = await db.Set<Operation>().SingleOrDefaultAsync(o => o.OperationId == key);
        if (order == "beforeNew") Assert.Null(receipt);
        else
        {
            Assert.NotNull(receipt);
            Assert.Equal(confirmed, receipt.ResultJson);
        }
    }
}
