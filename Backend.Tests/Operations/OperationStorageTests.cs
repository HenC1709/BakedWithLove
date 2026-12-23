using System.Net;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Operations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task OperationTransactionReservesWriterBeforeFirstQuery()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        scenario.Probe.AfterBegin = async () =>
        {
            entered.TrySetResult();
            await scenario.Release.Task.WaitAsync(TimeSpan.FromSeconds(10));
        };
        var pending = scenario.Post("batch", BatchInput(scenario));
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var path = scenario.App.Configuration["Storage:DatabasePath"]!;
            await using var other = new SqliteConnection(ProvisioningDatabase.ConnectionString(path, SqliteOpenMode.ReadWrite));
            await other.OpenAsync();
            var busy = Assert.Throws<SqliteException>(() => other.BeginTransaction(deferred: false));
            Assert.Equal(5, busy.SqliteErrorCode);
            await scenario.AssertRows(0, 7);
        }
        finally
        {
            scenario.Release.TrySetResult();
        }
        using var response = await pending;
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await scenario.AssertRows(1, 8);
    }

    [Fact]
    public async Task OperationTransactionBusyDatabaseRecoversWithoutFalseConfirmation()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var json = BatchInput(scenario);
        await using (var blocker = await db.Database.BeginTransactionAsync())
        {
            // Sin cambios de filas, la reserva inmediata de la otra conexión ya impide el segundo escritor.
            using var busy = await scenario.Post("batch", json);
            await CheckProblem(busy, 503, "authentication_unavailable");
            Assert.False(busy.Headers.Contains("Set-Cookie"));
            await blocker.RollbackAsync();
        }
        await scenario.AssertRows(0, 7);
        using var retry = await scenario.Post("batch", json);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        await scenario.AssertRows(1, 8);
    }

    [Fact]
    public async Task OperationTransactionFailureBeforeCommitRollsBackSequenceAndReceipt()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        var json = BatchInput(scenario);
        using var failed = await scenario.Post("batchRollback", json);
        await CheckProblem(failed, 503, "authentication_unavailable");
        await scenario.AssertRows(0, 7);
        using var missing = await scenario.Client.GetAsync(scenario.Path);
        await CheckProblem(missing, 404, "not_found");
        using var retry = await scenario.Post("batch", json);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        await scenario.AssertRows(1, 8);
    }

    [Fact]
    public async Task OperationTransactionSequenceFailureDoesNotPersistEarlierInserts()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER synthetic_reject_sequence BEFORE UPDATE OF Sequence ON SiteState
            WHEN EXISTS(SELECT 1 FROM Operations) AND EXISTS(SELECT 1 FROM SyntheticEffects)
            BEGIN SELECT RAISE(ABORT, 'synthetic'); END;
            """);
        using var failed = await scenario.Post("batch", BatchInput(scenario));
        await CheckProblem(failed, 503, "authentication_unavailable");
        await scenario.AssertRows(0, 7);
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER synthetic_reject_sequence");
        using var retry = await scenario.Post("batch", BatchInput(scenario));
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        await scenario.AssertRows(1, 8);
    }

    [Fact]
    public async Task OperationTransactionCleanupYieldsToWriterAndResumes()
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this, catalog: true);
        var json = BatchInput(scenario);
        using var old = await scenario.Post("batch", json);
        Assert.Equal(HttpStatusCode.Created, old.StatusCode);
        scenario.Advance(TimeSpan.FromDays(7));
        var pending = scenario.Post("batchPause", json, id: Guid.NewGuid());
        await scenario.FirstSaved.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            Assert.Equal(0, await scenario.Sweep());
            Assert.False(pending.IsCompleted);
            await scenario.AssertRows(1, 8);
        }
        finally
        {
            scenario.Release.TrySetResult();
        }
        using var committed = await pending;
        Assert.Equal(HttpStatusCode.Created, committed.StatusCode);
        Assert.Equal(1, await scenario.Sweep());
        Assert.Equal(0, await scenario.Sweep());
        await scenario.AssertRows(2, 9);
    }

    private sealed class CleanupDeadlineClock(int expireAt) : TimeProvider
    {
        private int samples;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.Parse("2027-02-01T00:00:00Z");
        public override long GetTimestamp() => ++samples >= expireAt
            ? OperationCleanup.Budget.Ticks : 0;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task OperationTransactionCleanupHonorsDeadlineBeforeAndAfterUpdate(int sample)
    {
        await using var scenario = new OperationScenario();
        await scenario.Start(this);
        using var created = await scenario.Post();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var cleanup = new OperationCleanup(scenario.App.Configuration, new CleanupDeadlineClock(sample),
            NullLogger<OperationCleanup>.Instance);
        Assert.Equal(0, await cleanup.SweepAsync(default));
        await using var scope = scenario.App.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.Null((await db.Set<Operation>().AsNoTracking().SingleAsync()).ClearedAtUtc);
        scenario.Advance(TimeSpan.FromDays(7));
        Assert.Equal(1, await scenario.Sweep());
    }
}
