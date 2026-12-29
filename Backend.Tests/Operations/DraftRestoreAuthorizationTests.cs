using System.Net;
using System.Net.Http.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Theory]
    [InlineData("edit")]
    [InlineData("publish")]
    public async Task DraftRestoreRequiresBothPermissionsForCreationReplayAndRecovery(string permission)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var source = await PrepareRestoration(scenario);
        var result = await ConfirmRestore(scenario, source, scenario.RevisionId);
        var draftId = result.GetProperty("draftId").GetGuid();
        await RevokeOperationAccess(scenario, "permission", permission);
        using var restricted = scenario.NewClient();
        await LoginAsEditor(restricted);
        restricted.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(restricted));
        using var fresh = await RestoreDraft(restricted, Guid.NewGuid(), source);
        using var replay = await RestoreDraft(restricted, scenario.Id, source);
        using var lookup = await restricted.GetAsync(scenario.Path);
        using var disguised = await restricted.PostAsJsonAsync(DraftPath, new { operationId = scenario.Id });
        foreach (var response in new[] { fresh, replay, lookup, disguised })
        {
            await CheckProblem(response, 403, "forbidden");
            Assert.DoesNotContain(draftId.ToString(), await response.Content.ReadAsStringAsync());
        }

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var receipt = await db.Set<Operation>().AsNoTracking().SingleAsync(o => o.OperationId == scenario.Id);
        Assert.Equal("draft.restore", receipt.Kind);
        Assert.Equal(result.GetRawText(), receipt.ResultJson);
        Assert.Equal(2, await db.Set<Operation>().CountAsync());
        Assert.Equal(3, await db.Set<Revision>().CountAsync());
        Assert.Equal(draftId, (await db.Set<SiteState>().AsNoTracking().SingleAsync()).DraftRevisionId);
        if (permission == "edit") return;
        await SetVisibility(restricted, MenuData.First, new(Guid.NewGuid(), draftId, 0, "retired"));
        using var discard = await restricted.PostAsJsonAsync(DiscardPath, new { operationId = Guid.NewGuid(), draftId, draftVersion = 1 });
        Assert.Equal(HttpStatusCode.NoContent, discard.StatusCode);
        using var ordinary = await restricted.PostAsJsonAsync(DraftPath, new { operationId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Created, ordinary.StatusCode);
        Assert.Null((await db.Set<Revision>().SingleAsync(r => r.PublishedAtUtc == null)).RestoredFromId);
    }

    [Fact]
    public async Task DraftRestoreRejectsMissingSessionTokenAndRevocationBeforeReservation()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var source = await PrepareRestoration(scenario);
        using var anonymous = scenario.NewClient();
        anonymous.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(anonymous));
        using var challenge = await RestoreDraft(anonymous, scenario.Id, source);
        await CheckProblem(challenge, 401, "unauthenticated");
        using var browser = scenario.NewClient();
        await LoginAsEditor(browser);
        using var missing = await RestoreDraft(browser, scenario.Id, source);
        await CheckProblem(missing, 400, "invalid_csrf");
        scenario.Probe.BeforeBegin = async () =>
        {
            scenario.Probe.BeforeBegin = null;
            await RevokeOperationAccess(scenario, "permission", "publish");
        };
        using var denied = await RestoreDraft(scenario.Client, scenario.Id, source);
        await CheckProblem(denied, 401, "unauthenticated");
        Assert.Null(scenario.Probe.BeforeBegin);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.False(await db.Set<Operation>().AnyAsync(o => o.OperationId == scenario.Id));
        Assert.Null((await db.Set<SiteState>().SingleAsync()).DraftRevisionId);
        Assert.Equal(2, await db.Set<Revision>().CountAsync());
    }
}
