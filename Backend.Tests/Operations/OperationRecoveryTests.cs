using System.Net;
using System.Security.Claims;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using BakedWithLove.Api.Features.Operations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task OperationJournalSeparatesAuthorsWithSameKey()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        using var first = await scenario.Post();
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        using var other = scenario.NewClient();
        using var anonymous = await other.GetAsync(scenario.Path);
        await CheckProblem(anonymous, 401, "unauthenticated");
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Id = "other-id", UserName = "another", IsActive = true };
        Assert.True((await users.CreateAsync(user, TestPassword)).Succeeded);
        Assert.True((await users.AddClaimAsync(user, new Claim(EditorialIdentity.PermissionClaim, "edit"))).Succeeded);
        using var login = await Submit(other, await RequestToken(other), name: "another");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        other.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(other));
        using var missing = await other.GetAsync(scenario.Path);
        await CheckProblem(missing, 404, "not_found");
        await scenario.SeedDraft();
        using var second = await scenario.Post("discard", client: other);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        using var otherRead = await other.GetAsync(scenario.Path);
        var otherReceipt = await DraftBody(otherRead);
        Assert.Equal(204, otherReceipt.GetProperty("status").GetInt32());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, otherReceipt.GetProperty("result").ValueKind);
        using var authorRead = await scenario.Client.GetAsync(scenario.Path);
        var authorReceipt = await DraftBody(authorRead);
        Assert.Equal(201, authorReceipt.GetProperty("status").GetInt32());
        Assert.Equal(await first.Content.ReadAsStringAsync(), authorReceipt.GetProperty("result").GetRawText());
        using var replay = await scenario.Post();
        Assert.Equal(await first.Content.ReadAsStringAsync(), await replay.Content.ReadAsStringAsync());
        await scenario.AssertRows(2);
    }

    [Fact]
    public async Task OperationJournalRejectsRevokedTicketAndNewSessionWithoutOriginalPermission()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        using var created = await scenario.Post();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var security = scenario.App.Services.GetRequiredService<EditorialSecurityChanges>();
        Assert.True((await security.SetPermissionAsync(Account, "edit", false, default)).Succeeded);
        using var revoked = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(revoked, 401, "unauthenticated");
        using var fresh = scenario.NewClient();
        await LoginAsEditor(fresh);
        using var forbidden = await fresh.GetAsync(scenario.Path);
        await CheckProblem(forbidden, 403, "forbidden");
        fresh.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(fresh));
        using var retry = await scenario.Post(client: fresh);
        await CheckProblem(retry, 403, "forbidden");
        await scenario.AssertRows(1);
    }

    [Fact]
    public async Task OperationJournalDoesNotReplayUnknownVersionOrRevealOtherPermission()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        using var created = await scenario.Post();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await db.Set<Operation>().ExecuteUpdateAsync(s => s.SetProperty(o => o.NormalizationVersion, 999));
        using var incompatible = await scenario.Post();
        await CheckProblem(incompatible, 409, "operation_conflict");
        foreach (var kind in new[] { "publication.create", "availability.batch", "unknown" })
        {
            await db.Set<Operation>().ExecuteUpdateAsync(s => s.SetProperty(o => o.Kind, kind));
            using var forbidden = await scenario.Client.GetAsync(scenario.Path);
            await CheckProblem(forbidden, 403, "forbidden");
        }
        await scenario.AssertRows(1);
    }

    [Fact]
    public async Task OperationJournalCleanupIsBoundedAndPreservesLiveReceipts()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        using var created = await scenario.Post();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        for (var i = 0; i <= OperationCleanup.BatchSize; i++)
        {
            db.Add(new Operation
            {
                AuthorId = Account,
                OperationId = Guid.NewGuid(),
                Kind = "draft.discard",
                NormalizationVersion = 1,
                Fingerprint = new byte[32],
                ConfirmedAtUtc = 1,
                ExpiresAtUtc = 604801,
                StatusCode = 204
            });
        }
        await db.SaveChangesAsync();
        Assert.Equal(OperationCleanup.BatchSize, await scenario.Sweep());
        Assert.Equal(1, await scenario.Sweep());
        Assert.Equal(0, await scenario.Sweep());
        Assert.Equal(OperationCleanup.BatchSize + 1, await db.Set<Operation>().CountAsync(o => o.ClearedAtUtc != null));
        using var active = await scenario.Client.GetAsync(scenario.Path);
        Assert.Equal(HttpStatusCode.OK, active.StatusCode);
    }
}
