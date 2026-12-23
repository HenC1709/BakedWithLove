using System.Diagnostics;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace BakedWithLove.Api.Tests.Data;

public sealed partial class StorageReadinessTests
{
    private static readonly DateTimeOffset Cutoff = DateTimeOffset.FromUnixTimeSeconds(100);

    private AdministrativeSessionCleanup Cleanup(TimeProvider? clock = null) => new(
        new ConfigurationManager { ["Storage:DatabasePath"] = DatabasePath },
        NullLogger<AdministrativeSessionCleanup>.Instance, clock);

    private sealed class BudgetClock : TimeProvider
    {
        private int reads;
        public override long GetTimestamp() => ++reads <= 2 ? 0 : 5 * TimestampFrequency;
    }

    private BakedWithLoveDbContext SeedSessions(int expired)
    {
        Migrate();
        var db = Open();
        db.Database.ExecuteSqlInterpolated($"""
            INSERT INTO AspNetUsers(Id,IsActive,CreatedAtUtc,EmailConfirmed,PhoneNumberConfirmed,
                TwoFactorEnabled,LockoutEnabled,AccessFailedCount) VALUES ('synthetic',1,'2025-01-01',0,0,0,0,0);
            WITH RECURSIVE numbers(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM numbers WHERE n < {expired})
            INSERT INTO AdministrativeSessions(Id,UserId,CreatedAtUtc,ExpiresAtUtc,RevokedAtUtc)
                SELECT printf('%064x',n),'synthetic',1,100,CASE WHEN n%2=0 THEN 2 END FROM numbers;
            INSERT INTO AdministrativeSessions(Id,UserId,CreatedAtUtc,ExpiresAtUtc,RevokedAtUtc)
                VALUES (printf('%064x',5000),'synthetic',1,101,NULL),(printf('%064x',5001),'synthetic',1,101,2);
            """);
        return db;
    }

    [Fact]
    public async Task CleanupBoundsPassAndKeepsUnexpiredSessionsIncludingRevocations()
    {
        using var db = SeedSessions(1001);
        var cleanup = Cleanup();
        Assert.Equal(1000, await cleanup.SweepAsync(Cutoff, default));
        Assert.Equal(3, db.Set<AdministrativeSession>().Count());
        Assert.Equal(1, await cleanup.SweepAsync(Cutoff, default));
        Assert.Equal(0, await cleanup.SweepAsync(Cutoff, default));
        var kept = db.Set<AdministrativeSession>().ToList();
        Assert.Equal(2, kept.Count);
        Assert.All(kept, row => Assert.Equal(101, row.ExpiresAtUtc));
        Assert.Single(kept, row => row.RevokedAtUtc != null);
        Assert.Equal(2, await cleanup.SweepAsync(Cutoff.AddSeconds(1), default));
    }

    [Fact]
    public async Task CleanupStartsNoFurtherBatchAtFiveSeconds()
    {
        using var db = SeedSessions(201);
        Assert.Equal(100, await Cleanup(new BudgetClock()).SweepAsync(Cutoff, default));
        Assert.Equal(103, db.Set<AdministrativeSession>().Count());
    }

    [Fact]
    public async Task CleanupCommitsEachBatchAndRecoversAfterSecondBatchFails()
    {
        using var db = SeedSessions(201);
        db.Database.ExecuteSqlRaw("""
            CREATE TRIGGER stop_cleanup BEFORE DELETE ON AdministrativeSessions
            WHEN OLD.Id = printf('%064x', 150) BEGIN SELECT RAISE(ABORT,'synthetic'); END;
            """);
        var cleanup = Cleanup();
        Assert.Equal(100, await cleanup.SweepAsync(Cutoff, default));
        Assert.Equal(103, db.Set<AdministrativeSession>().Count());
        db.Database.ExecuteSqlRaw("DROP TRIGGER stop_cleanup");
        Assert.Equal(101, await cleanup.SweepAsync(Cutoff, default));
        Assert.Equal(2, db.Set<AdministrativeSession>().Count());
    }

    [Fact]
    public async Task CleanupYieldsToWriterWithoutInterruptingPublicHealthOrReadiness()
    {
        using var db = SeedSessions(3);
        var cleanup = Cleanup();
        await using var app = await StartServer();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await Check(client, true);
        await using (var writer = await db.Database.BeginTransactionAsync())
        {
            db.Database.ExecuteSqlRaw("UPDATE AdministrativeSessions SET RevokedAtUtc=3 WHERE ExpiresAtUtc=100");
            var timer = Stopwatch.StartNew();
            var sweep = Task.Run(() => cleanup.SweepAsync(Cutoff, default));
            await Check(client, true);
            Assert.Equal(0, await sweep.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.InRange(timer.Elapsed, TimeSpan.FromMilliseconds(800), TimeSpan.FromSeconds(5));
            await writer.CommitAsync();
        }
        Assert.Equal(5, db.Set<AdministrativeSession>().Count());
        Assert.Equal(3, await cleanup.SweepAsync(Cutoff, default));
        await Check(client, true);
    }

    [Fact]
    public async Task CleanupNeverCreatesStorageMigratesOrIgnoresCancellation()
    {
        var cleanup = Cleanup();
        Assert.Equal(0, await cleanup.SweepAsync(Cutoff, default));
        Assert.False(File.Exists(DatabasePath));
        Migrate(CatalogSchema.Identity);
        Assert.Equal(0, await cleanup.SweepAsync(Cutoff, default));
        using var db = Open();
        Assert.Equal(new[] { CatalogSchema.Sessions, CatalogSchema.Commercial }, db.Database.GetPendingMigrations());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            cleanup.SweepAsync(Cutoff, new CancellationToken(true)));
    }
}
