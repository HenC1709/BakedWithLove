using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static async Task<JsonElement> ReadHistory(HttpClient client)
    {
        using var response = await client.GetAsync(Publications);
        return await DraftBody(response);
    }

    [Fact]
    public async Task PublicationHistoryEmptyBeforeAndAfterFirstPublication()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, lifecycle: true, publisher: true);
        var empty = JsonSerializer.SerializeToElement(new { items = Array.Empty<object>() });
        Assert.True(JsonElement.DeepEquals(empty, await ReadHistory(scenario.Client)));
        var draft = await SeedPublication(scenario);
        Assert.True(JsonElement.DeepEquals(empty, await ReadHistory(scenario.Client)));
        var input = new PublicationInput(scenario.Id, draft.Id, 1, null);
        using var published = await scenario.Client.PostAsJsonAsync(Publications, input);
        Assert.Equal(HttpStatusCode.Created, published.StatusCode);
        Assert.True(JsonElement.DeepEquals(empty, await ReadHistory(scenario.Client)));
        await CheckPublicationState(scenario, draft.Id, true);
    }

    [Fact]
    public async Task PublicationHistoryOnlyPublishReturnsExactOrderedMetadataWithoutWrites()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var old = await db.Set<Revision>().AsNoTracking().Where(r => r.Id != scenario.DraftId && r.Id != scenario.RevisionId)
            .Select(r => r.Id).SingleAsync();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { Id = "publisher-id", UserName = "publisher", IsActive = true };
        Assert.True((await users.CreateAsync(user, TestPassword)).Succeeded);
        Assert.True((await users.AddClaimAsync(user, new Claim(EditorialIdentity.PermissionClaim, "publish"))).Succeeded);
        using var publisher = scenario.NewClient();
        using var login = await Submit(publisher, await RequestToken(publisher), name: user.UserName);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var draftDenied = await publisher.GetAsync(DraftPath);
        await CheckProblem(draftDenied, 403, "forbidden");
        using var stockDenied = await publisher.GetAsync(AvailabilityPath);
        await CheckProblem(stockDenied, 403, "forbidden");
        publisher.DefaultRequestHeaders.Add("X-CSRF-TOKEN", await RequestToken(publisher));
        var client = scenario.Client;
        var first = ReviewedPublication(Guid.NewGuid(), await Preview(client));
        using var published = await publisher.PostAsJsonAsync(Publications, first);
        Assert.Equal(HttpStatusCode.Created, published.StatusCode);
        scenario.Advance(TimeSpan.FromMinutes(1));
        using var clone = await SendDraft(scenario, false, Guid.NewGuid());
        var current = (await DraftBody(clone, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        await SetVisibility(client, MenuData.First, new(Guid.NewGuid(), current, 0, "retired"));
        var next = ReviewedPublication(Guid.NewGuid(), await Preview(client));
        using var latest = await client.PostAsJsonAsync(Publications, next);
        Assert.Equal(HttpStatusCode.Created, latest.StatusCode);
        using var active = await SendDraft(scenario, false, Guid.NewGuid());
        var draft = (await DraftBody(active, HttpStatusCode.Created)).GetProperty("draftId").GetGuid();
        var change = new Features.Operations.AvailabilityBatchInput(Guid.NewGuid(), current, "soldOut", [new(MenuData.Second, 0)]);
        var batch = await ConfirmBatch(client, change, 10);
        publisher.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");

        var tied = new[] { old, scenario.RevisionId }.Order().ToArray();
        var expected = JsonSerializer.SerializeToElement(new
        {
            items = new[]
            {
                new { revisionId = scenario.DraftId, publishedAt = "2026-12-17T10:00:00Z", authorId = user.Id },
                new { revisionId = tied[0], publishedAt = "2026-12-01T01:00:00Z", authorId = Account },
                new { revisionId = tied[1], publishedAt = "2026-12-01T01:00:00Z", authorId = Account }
            }
        });
        await db.Database.OpenConnectionAsync();
        await using var observer = db.Database.GetDbConnection().CreateCommand();
        observer.CommandText = "PRAGMA data_version";
        var before = await observer.ExecuteScalarAsync();
        Assert.NotNull(before);
        var history = await ReadHistory(publisher);
        Assert.True(JsonElement.DeepEquals(expected, history), history.GetRawText());
        Assert.Equal(history.GetRawText(), (await ReadHistory(publisher)).GetRawText());
        Assert.Equal(before, await observer.ExecuteScalarAsync());
        var state = await db.Set<SiteState>().AsNoTracking().SingleAsync();
        Assert.Equal(current, state.PublishedRevisionId);
        Assert.Equal(draft, state.DraftRevisionId);
        Assert.Equal(10, state.Sequence);
        Assert.Equal(5, await db.Set<Revision>().CountAsync());
        Assert.Equal(0, (await db.Set<Revision>().AsNoTracking().SingleAsync(r => r.Id == draft)).DraftVersion);
        Assert.Equal(6, await db.Set<Operation>().CountAsync());
        await CheckBatchHistory(db, change, batch);
        await VerifyGuards(db);
        Assert.Equal("ok", await db.Database.SqlQueryRaw<string>("SELECT integrity_check AS Value FROM pragma_integrity_check").SingleAsync());
    }

    [Fact]
    public async Task PublicationHistoryRejectsAnonymousRevokedAndMissingPublish()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var anonymous = scenario.NewClient();
        using var challenge = await anonymous.GetAsync(Publications);
        await CheckProblem(challenge, 401, "unauthenticated");
        await RevokeOperationAccess(scenario, "permission", "publish");
        using var revoked = await scenario.Client.GetAsync(Publications);
        await CheckProblem(revoked, 401, "unauthenticated");
        using var editor = scenario.NewClient();
        await LoginAsEditor(editor);
        using var forbidden = await editor.GetAsync(Publications);
        await CheckProblem(forbidden, 403, "forbidden");
        await scenario.AssertRows(0, 7);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublicationHistoryRevalidatesAccessAndFinalExpiry(bool expire)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        var barrier = new MenuBarrier { PauseBefore = expire ? "FROM \"Revisions\"" : "AdministrativeSessions" };
        scenario.Probe.ReadBarrier = barrier;
        var pending = scenario.Client.GetAsync(Publications);
        try
        {
            await barrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            if (expire) ticketClock.Now = ticketClock.Now.AddHours(8);
            else await RevokeOperationAccess(scenario, "permission", "publish");
        }
        finally { barrier.Resume.TrySetResult(); }

        using var result = await pending;
        await CheckProblem(result, 401, "unauthenticated");
        var body = await result.Content.ReadAsStringAsync();
        Assert.DoesNotContain("revisionId", body);
        Assert.DoesNotContain("authorId", body);
        await scenario.AssertRows(0, 7);
    }

    [Fact]
    public async Task PublicationHistoryKeepsCurrentPointerAndRowsInOneSnapshot()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true, lifecycle: true);
        using var reader = scenario.NewClient();
        await LoginAsEditor(reader);
        var before = await ReadHistory(reader);
        var prior = Assert.Single(before.GetProperty("items").EnumerateArray());
        var writer = scenario.Client;
        var input = ReviewedPublication(scenario.Id, await Preview(writer));
        var barrier = new MenuBarrier { PauseBefore = "FROM \"Revisions\"" };
        scenario.Probe.ReadBarrier = barrier;
        var pending = ReadHistory(reader);
        try
        {
            await barrier.Paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            using var published = await writer.PostAsJsonAsync(Publications, input);
            Assert.Equal(HttpStatusCode.Created, published.StatusCode);
            Assert.False(pending.IsCompleted);
        }
        finally { barrier.Resume.TrySetResult(); }

        Assert.Equal(before.GetRawText(), (await pending).GetRawText());
        var after = (await ReadHistory(reader)).GetProperty("items");
        Assert.Equal(2, after.GetArrayLength());
        Assert.Contains(after.EnumerateArray(), item => JsonElement.DeepEquals(item, prior));
        Assert.Contains(after.EnumerateArray(), item => item.GetProperty("revisionId").GetGuid() == scenario.RevisionId);
        Assert.DoesNotContain(after.EnumerateArray(), item => item.GetProperty("revisionId").GetGuid() == scenario.DraftId);
    }
}
