using System.Net.Http.Json;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    public static IEnumerable<object[]> VisibilityRevocations()
    {
        foreach (var method in new[] { "session", "permission", "inactive", "stamp" })
            foreach (var order in new[] { "beforeNew", "beforeReceipts", "writerFirst", "replayFirst", "readFirst" })
                yield return [method, order];
    }

    [Theory]
    [MemberData(nameof(VisibilityRevocations))]
    public async Task VisibilityAuthorizationDuringRevocation(string method, string order)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var input = Retirement(scenario);
        Task<HttpResponseMessage> Send() => scenario.Client.PatchAsJsonAsync(VisibilityPath(MenuData.First), input);
        Task<HttpResponseMessage> Read() => scenario.Client.GetAsync(scenario.Path);
        var original = order is "beforeReceipts" or "readFirst" or "replayFirst"
            ? await SetVisibility(scenario.Client, MenuData.First, input) : null;
        var revokeFirst = order is "beforeNew" or "beforeReceipts";
        var remaining = order == "beforeReceipts" ? 2 : 1;
        async Task Pause()
        {
            if (!revokeFirst) scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            if (Interlocked.Decrement(ref remaining) == 0) scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(20));
        }
        if (revokeFirst) scenario.Probe.BeforeBegin = Pause;
        else if (order == "writerFirst") scenario.Probe.BeforeCommit = Pause;
        else scenario.Probe.AfterBegin = Pause;

        var pending = order == "readFirst" ? Read() : Send();
        var lookup = order == "beforeReceipts" ? Read() : null;
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        scenario.Probe.BeforeBegin = null;
        var revoke = Task.Run(() => RevokeOperationAccess(scenario, method, "edit"));
        try
        {
            if (revokeFirst) await revoke;
            else
            {
                await scenario.WaitForSecondWriter();
                Assert.False(revoke.IsCompleted);
            }
        }
        finally { scenario.Release.TrySetResult(); }
        using var response = await pending;
        await revoke;
        static async Task Denied(HttpResponseMessage result)
        {
            await CheckProblem(result, 401, "unauthenticated");
            Assert.DoesNotContain("draftId", await result.Content.ReadAsStringAsync());
        }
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
            var body = await DraftBody(response);
            if (order == "readFirst") Assert.Equal(original, body.GetProperty("result").GetRawText());
            else if (order == "replayFirst") Assert.Equal(original, body.GetRawText());
            else Assert.Equal(4, body.GetProperty("draftVersion").GetInt64());
            using var retry = await Send();
            await Denied(retry);
        }
        using var denied = await Read();
        await Denied(denied);
        if (method == "permission" && order == "beforeReceipts")
        {
            using var fresh = scenario.NewClient();
            await LoginAsEditor(fresh);
            using var forbidden = await fresh.GetAsync(scenario.Path);
            await CheckProblem(forbidden, 403, "forbidden");
        }
        await CheckRetirement(scenario, order != "beforeNew");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VisibilityRollbackAfterSavingReceipt(bool expireSession)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var input = Retirement(scenario);
        var saved = false;
        scenario.Probe.AfterSave = async db =>
        {
            scenario.Probe.AfterSave = null;
            Assert.NotNull(db.Database.CurrentTransaction);
            Assert.Equal(input.OperationId, (await db.Set<Operation>().AsNoTracking().SingleAsync()).OperationId);
            Assert.Equal(4, (await db.Set<Revision>().AsNoTracking().SingleAsync(r => r.Id == input.DraftId)).DraftVersion);
            await CheckRetirement(scenario, false);
            saved = true;
            if (expireSession) ticketClock.Now = ticketClock.Now.AddHours(8);
        };
        if (!expireSession) scenario.Probe.BeforeCommit = () => throw new IOException("Confirmación no disponible.");
        using var failure = await scenario.Client.PatchAsJsonAsync(VisibilityPath(MenuData.First), input);
        Assert.True(saved);
        await CheckProblem(failure, expireSession ? 401 : 503, expireSession ? "unauthenticated" : "authentication_unavailable");
        await CheckRetirement(scenario, false);
        if (expireSession) return;
        using var missing = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(missing, 404, "not_found");
        await SetVisibility(scenario.Client, MenuData.First, input);
        await CheckRetirement(scenario, true);
    }
}
