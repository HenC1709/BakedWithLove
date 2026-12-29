using System.Net;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Features.Authentication;
using BakedWithLove.Api.Tests.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static string BatchInput(OperationScenario scenario, long first = 0, long second = 0, Guid? revision = null) =>
        JsonSerializer.Serialize(new
        {
            revisionId = revision ?? scenario.RevisionId,
            availability = "soldOut",
            items = new[]
            {
                new { productId = MenuData.First, stockVersion = first },
                new { productId = MenuData.Second, stockVersion = second }
            }
        });

    private async Task RevokeOperationAccess(OperationScenario scenario, string method, string permission = "availability")
    {
        var services = scenario.App.Services;
        var changes = services.GetRequiredService<EditorialSecurityChanges>();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        switch (method)
        {
            case "session":
                var ticket = ReadTicket(scenario.App, scenario.Cookies);
                var sessions = scope.ServiceProvider.GetRequiredService<EditorialSessions>();
                Assert.True(await sessions.RevokeAsync(ticket.Principal, ticket.Properties.ExpiresUtc!.Value, ticketClock, default));
                break;
            case "permission":
                Assert.True((await changes.SetPermissionAsync(Account, permission, false, default)).Succeeded);
                break;
            case "inactive":
                Assert.True((await changes.SetActiveAsync(Account, false, default)).Succeeded);
                break;
            case "stamp":
                {
                    await using var transaction = await db.Database.BeginTransactionAsync();
                    var stamp = Guid.NewGuid().ToString();
                    Assert.Equal(1, await db.Users.Where(u => u.Id == Account)
                        .ExecuteUpdateAsync(s => s.SetProperty(u => u.SecurityStamp, stamp)));
                    await transaction.CommitAsync();
                    break;
                }
            default:
                throw new ArgumentOutOfRangeException(nameof(method));
        }
    }

    [Theory]
    [InlineData("session")]
    [InlineData("permission")]
    [InlineData("inactive")]
    [InlineData("stamp")]
    public async Task OperationTransactionRevocationFirstRejectsNewReplayAndRead(string method)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        var json = BatchInput(scenario);
        using var initial = await scenario.Post("batch", json);
        Assert.Equal(HttpStatusCode.Created, initial.StatusCode);
        await scenario.AssertRows(1, 8);

        // Los tres tickets ya pasaron el middleware. Ninguna petición tiene aún la reserva de escritura.
        var arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var remaining = 3;
        scenario.Probe.BeforeBegin = async () =>
        {
            if (Interlocked.Decrement(ref remaining) == 0) arrived.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(15));
        };
        var pending = new[]
        {
            scenario.Post("batch", json, id: Guid.NewGuid()),
            scenario.Post("batch", json),
            scenario.Client.GetAsync(scenario.Path)
        };
        try
        {
            await arrived.Task.WaitAsync(TimeSpan.FromSeconds(10));
            scenario.Probe.BeforeBegin = null;
            await RevokeOperationAccess(scenario, method);
        }
        finally
        {
            scenario.Release.TrySetResult();
        }
        foreach (var task in pending)
        {
            using var denied = await task;
            await CheckProblem(denied, 401, "unauthenticated");
            Assert.DoesNotContain("batchId", await denied.Content.ReadAsStringAsync());
        }
        await scenario.AssertRows(1, 8);
    }

    [Theory]
    [InlineData("session")]
    [InlineData("permission")]
    [InlineData("inactive")]
    [InlineData("stamp")]
    public async Task OperationTransactionWriterFirstKeepsCommitAndRejectsLaterRequests(string method)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        var json = BatchInput(scenario);
        var pending = scenario.Post("batchPause", json);
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var revoke = Task.Run(() => RevokeOperationAccess(scenario, method));
        try
        {
            await scenario.WaitForSecondWriter();
            Assert.False(revoke.IsCompleted);
        }
        finally
        {
            scenario.Release.TrySetResult();
        }
        using var committed = await pending;
        Assert.Equal(HttpStatusCode.Created, committed.StatusCode);
        await revoke;
        using var retry = await scenario.Post("batch", json);
        await CheckProblem(retry, 401, "unauthenticated");
        using var read = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(read, 401, "unauthenticated");
        await scenario.AssertRows(1, 8);
    }

    [Fact]
    public async Task OperationTransactionRechecksExpirationWhileWaitingForWriter()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        scenario.Probe.BeforeBegin = () =>
        {
            ticketClock.Now = ticketClock.Now.AddHours(8);
            return Task.CompletedTask;
        };
        using var expired = await scenario.Post("batch", BatchInput(scenario));
        await CheckProblem(expired, 401, "unauthenticated");
        await scenario.AssertRows(0, 7);
    }
}
