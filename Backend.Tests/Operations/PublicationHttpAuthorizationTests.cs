using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using BakedWithLove.Api.Features.Availability;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static async Task CheckPublicationState(OperationScenario scenario, Guid id, bool committed)
    {
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var state = await db.Set<SiteState>().SingleAsync();
        Assert.Equal(committed ? 1 : 0, state.Sequence);
        Assert.Equal(committed ? id : (Guid?)null, state.PublishedRevisionId);
        Assert.Equal(committed ? (Guid?)null : id, state.DraftRevisionId);
        var revision = await db.Set<Revision>().SingleAsync();
        Assert.Equal(committed, revision.PublishedAtUtc.HasValue);
        Assert.Equal(committed ? Account : "inactive-id", revision.AuthorId);
        Assert.Equal(committed ? 1 : 0, await db.Set<Operation>().CountAsync());
        Assert.Equal(committed ? 1 : 0, await db.Set<Stock>().CountAsync());
        var entry = await db.Set<ProductEntryRow>().SingleOrDefaultAsync();
        if (revision.DraftVersion == 1)
            Assert.Equal(committed ? null : StockStatus.SoldOut, entry!.InitialAvailability);
    }

    [Fact]
    public async Task PublicationHttpRequiresAuthorPublishAndSessionToken()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true, publisher: true);
        var draft = await SeedPublication(scenario);
        var input = new PublicationInput(scenario.Id, draft.Id, 1, null);
        using var anonymous = scenario.NewClient();
        anonymous.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(anonymous));
        using var challenge = await anonymous.PostAsJsonAsync(Publications, input);
        await CheckProblem(challenge, 401, "unauthenticated");
        using var browser = scenario.NewClient();
        await LoginAsEditor(browser);
        using var missing = await browser.PostAsJsonAsync(Publications, input);
        await CheckProblem(missing, 400, "invalid_csrf");
        browser.DefaultRequestHeaders.Add("X-CSRF-TOKEN", scenario.Client.DefaultRequestHeaders.GetValues("X-CSRF-TOKEN"));
        using var wrong = await browser.PostAsJsonAsync(Publications, input);
        await CheckProblem(wrong, 400, "invalid_csrf");
        await CheckPublicationState(scenario, draft.Id, false);

        await RevokeOperationAccess(scenario, "permission", "edit");
        using var publisher = scenario.NewClient();
        await LoginAsEditor(publisher);
        publisher.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(publisher));
        using var published = await publisher.PostAsJsonAsync(Publications, input);
        var result = await DraftBody(published, HttpStatusCode.Created);
        await CheckPublicationReceipt(publisher, input, result.GetRawText());

        await using var scope = scenario.App.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var other = new ApplicationUser { Id = "other-id", UserName = "another", IsActive = true };
        Assert.True((await users.CreateAsync(other, TestPassword)).Succeeded);
        Assert.True((await users.AddClaimAsync(other, new Claim(EditorialIdentity.PermissionClaim, "publish"))).Succeeded);
        using var independent = scenario.NewClient();
        using var login = await Submit(independent, await RequestToken(independent), name: "another");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var hidden = await independent.GetAsync(scenario.Path);
        await CheckProblem(hidden, 404, "not_found");

        await RevokeOperationAccess(scenario, "permission", "publish");
        using var restricted = scenario.NewClient();
        await LoginAsEditor(restricted);
        restricted.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(restricted));
        using var forbidden = await restricted.PostAsJsonAsync(Publications, input);
        await CheckProblem(forbidden, 403, "forbidden");
        using var denied = await restricted.GetAsync(scenario.Path);
        await CheckProblem(denied, 403, "forbidden");
        await CheckPublicationState(scenario, draft.Id, true);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublicationHttpRollsBackBeforeCommit(bool expired)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true, publisher: true);
        var draft = await SeedPublication(scenario);
        var input = new PublicationInput(scenario.Id, draft.Id, 1, null);
        if (expired)
        {
            scenario.Probe.AfterSave = db =>
            {
                if (db.Set<Operation>().Local.Any()) ticketClock.Now = ticketClock.Now.AddHours(8);
                return Task.CompletedTask;
            };
        }
        else scenario.Probe.BeforeCommit = () => throw new IOException("Fallo de confirmación.");
        using var failed = await scenario.Client.PostAsJsonAsync(Publications, input);
        await CheckProblem(failed, expired ? 401 : 503, expired ? "unauthenticated" : "authentication_unavailable");
        await CheckPublicationState(scenario, draft.Id, false);
        if (expired) return;
        using var missing = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(missing, 404, "not_found");
        using var saved = await scenario.Client.PostAsJsonAsync(Publications, input);
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        await CheckPublicationState(scenario, draft.Id, true);
    }

    public static IEnumerable<object[]> PublicationRevocations()
    {
        foreach (var method in new[] { "session", "permission", "inactive", "stamp" })
            foreach (var order in new[] { "new", "replay", "writerFirst" })
                yield return [method, order];
    }

    [Theory]
    [MemberData(nameof(PublicationRevocations))]
    public async Task PublicationHttpSerializesRevocation(string method, string order)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true, publisher: true);
        var draft = await SeedPublication(scenario);
        var input = new PublicationInput(scenario.Id, draft.Id, 1, null);
        Task<HttpResponseMessage> Send() => scenario.Client.PostAsJsonAsync(Publications, input);
        if (order == "replay")
        {
            using var original = await Send();
            Assert.Equal(HttpStatusCode.Created, original.StatusCode);
        }

        var writerFirst = order == "writerFirst";
        var remaining = order == "replay" ? 2 : 1;
        async Task Pause()
        {
            if (writerFirst) scenario.Probe.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            if (Interlocked.Decrement(ref remaining) == 0) scenario.FirstSaved.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
        if (writerFirst) scenario.Probe.BeforeCommit = Pause;
        else scenario.Probe.BeforeBegin = Pause;
        var pending = Send();
        var recovery = order == "replay" ? scenario.Client.GetAsync(scenario.Path) : null;
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        scenario.Probe.BeforeBegin = null;
        var revoke = Task.Run(() => RevokeOperationAccess(scenario, method, "publish"));
        try
        {
            if (writerFirst)
            {
                await scenario.WaitForSecondWriter();
                Assert.False(revoke.IsCompleted);
            }
            else await revoke;
        }
        finally { scenario.Release.TrySetResult(); }
        using var response = await pending;
        await revoke;
        if (writerFirst)
        {
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            using var retry = await Send();
            await CheckProblem(retry, 401, "unauthenticated");
        }
        else
        {
            await CheckProblem(response, 401, "unauthenticated");
            Assert.DoesNotContain("revisionId", await response.Content.ReadAsStringAsync());
        }
        using var read = await (recovery ?? scenario.Client.GetAsync(scenario.Path));
        await CheckProblem(read, 401, "unauthenticated");
        Assert.DoesNotContain("revisionId", await read.Content.ReadAsStringAsync());
        await CheckPublicationState(scenario, draft.Id, order != "new");
    }
}
