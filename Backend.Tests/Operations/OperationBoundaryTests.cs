using System.Net;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using BakedWithLove.Api.Features.Operations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private sealed class ReceiptClock(long expiration, long firstOffset, long laterOffset) : TimeProvider
    {
        internal int Reads { get; private set; }
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.FromUnixTimeSeconds(expiration)
            .AddTicks(Reads++ == 0 ? firstOffset : laterOffset);
    }

    [Fact]
    public void OperationBoundaryDelegateOnlyReceivesSequenceAndCancellation()
    {
        var parameters = typeof(OperationJournal.Change).GetMethod("Invoke")!.GetParameters();
        Assert.Equal(new[] { typeof(long?), typeof(CancellationToken) }, parameters.Select(p => p.ParameterType));
    }

    [Fact]
    public async Task OperationBoundaryEarlyCommitCannotLeaveOrphanEffect()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        var json = BatchInput(scenario);
        using var interrupted = await scenario.Post("earlyCommit", json);
        await CheckProblem(interrupted, 503, "authentication_unavailable");
        await scenario.AssertRows(0, 7);
        using var retry = await scenario.Post("batch", json);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        await scenario.AssertRows(1, 8);
    }

    [Theory]
    [InlineData(0, -1, false, 404)]
    [InlineData(1, -1, true, 404)]
    [InlineData(-1, 1, false, 403)]
    [InlineData(-1, 1, true, 200)]
    [InlineData(0, 1, true, 404)]
    public async Task OperationBoundaryRecoveryUsesOneDecision(long first, long later, bool permitted, int expected)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        using var created = await scenario.Post();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var row = await db.Set<Operation>().AsNoTracking().SingleAsync();
        if (!permitted)
        {
            var changes = scenario.App.Services.GetRequiredService<EditorialSecurityChanges>();
            Assert.True((await changes.SetPermissionAsync(Account, "edit", false, default)).Succeeded);
        }
        using var client = scenario.NewClient();
        await LoginAsEditor(client);
        var clock = new ReceiptClock(row.ExpiresAtUtc, first, later);
        scenario.ResultClock = clock;
        using var response = await client.GetAsync(scenario.Path);
        var body = await response.Content.ReadAsStringAsync();
        if (!permitted) Assert.DoesNotContain("draftId", body);
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal(1, clock.Reads);
        if (expected == 200) Assert.Contains(row.ResultJson!, body);
    }
}
