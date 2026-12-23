using System.Net;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static async Task CheckDraftEffects(OperationScenario scenario, bool discard, bool committed)
    {
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        var exists = discard != committed;
        Assert.Equal(exists, state.DraftRevisionId.HasValue);
        Assert.Equal(discard ? 7 : 0, state.Sequence);
        Assert.Equal(discard ? scenario.RevisionId : (Guid?)null, state.PublishedRevisionId);
        Assert.Equal(exists ? 1 : 0, await db.Set<Revision>().CountAsync(r => r.PublishedAtUtc == null));
        if (exists)
        {
            var draft = await db.Set<Revision>().SingleAsync(r => r.Id == state.DraftRevisionId);
            Assert.Equal(discard ? 3 : 0, draft.DraftVersion);
            Assert.Equal(discard ? 3 : 0, await db.Set<ProductEntryRow>().CountAsync(e => e.RevisionId == draft.Id));
        }
        Assert.Equal(committed ? 1 : 0, await db.Set<Operation>().CountAsync());
        if (committed)
        {
            var receipt = await db.Set<Operation>().SingleAsync();
            Assert.Equal(scenario.Id, receipt.OperationId);
            Assert.Equal(discard ? "draft.discard" : "draft.create", receipt.Kind);
            Assert.Equal(discard ? 204 : 201, receipt.StatusCode);
        }
    }

    [Fact]
    public async Task DraftLifecycleRequiresSessionEditAndAntiforgery()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var browser = scenario.NewClient();
        using var anonymous = await browser.GetAsync(DraftPath);
        await CheckProblem(anonymous, 401, "unauthenticated");
        await LoginAsEditor(browser);
        foreach (var path in new[] { DraftPath, DiscardPath })
        {
            using var missing = await browser.PostAsync(path, null);
            await CheckProblem(missing, 400, "invalid_csrf");
        }
        await RevokeOperationAccess(scenario, "permission", "edit");
        using var restricted = scenario.NewClient();
        await LoginAsEditor(restricted);
        restricted.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(restricted));
        using var denied = await restricted.GetAsync(DraftPath);
        await CheckProblem(denied, 403, "forbidden");
        foreach (var path in new[] { DraftPath, DiscardPath })
        {
            using var response = await restricted.PostAsync(path, null);
            await CheckProblem(response, 403, "forbidden");
        }
        await CheckDraftEffects(scenario, true, false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DraftLifecycleRollbackAllowsSameKeyAfterFailedCommit(bool discard)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: discard, lifecycle: true);
        scenario.Probe.BeforeCommit = () => throw new IOException("Interrupción sintética.");
        using var failed = await SendDraft(scenario, discard);
        await CheckProblem(failed, 503, "authentication_unavailable");
        await CheckDraftEffects(scenario, discard, false);
        using var retried = await SendDraft(scenario, discard);
        Assert.Equal(discard ? HttpStatusCode.NoContent : HttpStatusCode.Created, retried.StatusCode);
        await CheckDraftEffects(scenario, discard, true);
    }

    public static IEnumerable<object[]> DraftRevocations()
    {
        foreach (var discard in new[] { false, true })
            foreach (var method in new[] { "session", "permission", "inactive", "stamp" })
                yield return [discard, method];
    }

    public static IEnumerable<object[]> DraftRevocationsBeforeBegin()
    {
        foreach (var pair in DraftRevocations())
            foreach (var replay in new[] { false, true })
                yield return [.. pair, replay];
    }

    [Theory]
    [MemberData(nameof(DraftRevocationsBeforeBegin))]
    public async Task DraftLifecycleRevocationFirstStopsWriterAndReplay(bool discard, string method, bool replay)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: discard, lifecycle: true);
        if (replay)
        {
            using var original = await SendDraft(scenario, discard);
            Assert.Equal(discard ? HttpStatusCode.NoContent : HttpStatusCode.Created, original.StatusCode);
        }
        scenario.Probe.BeforeBegin = async () =>
        {
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(15));
        };
        var pending = SendDraft(scenario, discard);
        try
        {
            await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
            scenario.Probe.BeforeBegin = null;
            await RevokeOperationAccess(scenario, method, "edit");
        }
        finally { scenario.Release.TrySetResult(); }
        using var response = await pending;
        await CheckProblem(response, 401, "unauthenticated");
        Assert.DoesNotContain("draftId", await response.Content.ReadAsStringAsync());
        await CheckDraftEffects(scenario, discard, replay);
    }

    [Theory]
    [MemberData(nameof(DraftRevocations))]
    public async Task DraftLifecycleWriterFirstCommitsBeforeRevocation(bool discard, string method)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: discard, lifecycle: true);
        scenario.Probe.BeforeCommit = async () =>
        {
            scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(15));
        };
        var pending = SendDraft(scenario, discard);
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var revoke = Task.Run(() => RevokeOperationAccess(scenario, method, "edit"));
        try
        {
            await scenario.WaitForSecondWriter();
            Assert.False(revoke.IsCompleted);
        }
        finally { scenario.Release.TrySetResult(); }
        using var response = await pending;
        Assert.Equal(discard ? HttpStatusCode.NoContent : HttpStatusCode.Created, response.StatusCode);
        await revoke;
        using var replay = await SendDraft(scenario, discard);
        await CheckProblem(replay, 401, "unauthenticated");
        using var read = await scenario.Client.GetAsync(DraftPath);
        await CheckProblem(read, 401, "unauthenticated");
        await CheckDraftEffects(scenario, discard, true);
    }
}
