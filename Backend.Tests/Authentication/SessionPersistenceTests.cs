using System.Data.Common;
using System.Net;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private sealed class AfterCommitFailure : DbTransactionInterceptor
    {
        internal bool Armed { get; set; }

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (!Armed)
                return Task.CompletedTask;
            Armed = false;
            throw new IOException("Fallo sintético después del commit.");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SessionFailureAfterCommitLeavesDurableStateWithoutPublishingCookies(bool logout)
    {
        using var certificate = LoopbackCertificate();
        var fault = new AfterCommitFailure();
        await using var app = await StartAuthentication(certificate, interceptor: fault);
        var jar = new CookieContainer();
        using var client = HttpsClient(app, certificate, jar);
        if (logout)
            await LoginAsEditor(client);
        var token = await RequestToken(client);
        fault.Armed = true;
        using var failed = await Submit(client, token, logout);
        await CheckProblem(failed, 503, "authentication_unavailable");
        Assert.False(failed.Headers.Contains("Set-Cookie"));
        Assert.False(fault.Armed);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var row = await db.Set<AdministrativeSession>().SingleAsync();
        Assert.Equal(logout, row.RevokedAtUtc.HasValue);
        if (logout)
            await RejectedSession(client, jar);
        else
            Assert.Null(jar.GetCookies(client.BaseAddress!)[AuthCookie]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SessionCommitFailureReturns503WithoutChangingCookies(bool logout)
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var jar = new CookieContainer();
        using var client = HttpsClient(app, certificate, jar);
        if (logout)
            await LoginAsEditor(client);
        var token = await RequestToken(client);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        // La FK diferida permite completar la sentencia y falla al confirmar la transacción.
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE FailCommit (UserId TEXT REFERENCES AspNetUsers(Id) DEFERRABLE INITIALLY DEFERRED);
            CREATE TRIGGER fail_create AFTER INSERT ON AdministrativeSessions
                BEGIN INSERT INTO FailCommit VALUES ('unknown'); END;
            CREATE TRIGGER fail_revoke AFTER UPDATE OF RevokedAtUtc ON AdministrativeSessions
                BEGIN INSERT INTO FailCommit VALUES ('unknown'); END;
            """);
        using var failed = await Submit(client, token, logout);
        await CheckProblem(failed, 503, "authentication_unavailable");
        Assert.False(failed.Headers.Contains("Set-Cookie"));
        var sessions = db.Set<AdministrativeSession>().AsNoTracking();
        Assert.Equal(logout ? 1 : 0, await sessions.CountAsync());
        Assert.False(await sessions.AnyAsync(s => s.RevokedAtUtc != null));
        if (logout)
        {
            using var active = await client.GetAsync(SessionPath);
            await CheckSession(active);
        }
        else
            Assert.Null(jar.GetCookies(client.BaseAddress!)[AuthCookie]);
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
        Assert.Equal("{\"status\":\"ready\"}", await client.GetStringAsync("/api/ready"));
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_create; DROP TRIGGER fail_revoke; DROP TABLE FailCommit;");
        using var retry = await Submit(client, token, logout);
        Assert.Equal(logout ? HttpStatusCode.NoContent : HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(logout, (await sessions.SingleAsync()).RevokedAtUtc.HasValue);
    }

    [Fact]
    public async Task ConcurrentLogoutCommitsOnlyOnce()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var first = new CookieContainer();
        var copy = new CookieContainer();
        using var client = HttpsClient(app, certificate, first);
        using var second = HttpsClient(app, certificate, copy);
        await LoginAsEditor(client);
        var token = await RequestToken(client);
        foreach (var name in new[] { AuthCookie, CsrfCookie })
            CopyCookie(client.BaseAddress!, first, copy, name);
        var results = await Task.WhenAll(Submit(client, token, logout: true), Submit(second, token, logout: true));
        using var success = Assert.Single(results, r => r.StatusCode == HttpStatusCode.NoContent);
        using var rejected = Assert.Single(results, r => r.StatusCode == HttpStatusCode.Unauthorized);
        await CheckProblem(rejected, 401, "unauthenticated");
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        Assert.NotNull((await db.Set<AdministrativeSession>().SingleAsync()).RevokedAtUtc);
    }

    private static void BackupSessions(string source, string target)
    {
        using var from = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = source,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        }.ToString());
        using var to = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = target,
            Pooling = false
        }.ToString());
        from.Open();
        to.Open();
        from.BackupDatabase(to);
    }

    [Fact]
    public async Task OfflineRecoveryInvalidatesTicketsFromBeforeRestoredRevocation()
    {
        using var certificate = LoopbackCertificate();
        var database = Path.Combine(temp.FullName, "synthetic.db");
        var backup = Path.Combine(temp.FullName, "before-logout.db");
        var original = new CookieContainer();
        var copy = new CookieContainer();
        await using (var app = await StartAuthentication(certificate))
        {
            using var client = HttpsClient(app, certificate, original);
            await LoginAsEditor(client);
            CopyCookie(client.BaseAddress!, original, copy, AuthCookie);
            BackupSessions(database, backup);
            using var logout = await Submit(client, await RequestToken(client), logout: true);
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
            await app.StopAsync();
        }

        // Ensayo de recuperación aislada de S11, sin servidor atendiendo solicitudes.
        BackupSessions(backup, database);
        var options = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(options, database);
        await using (var db = new BakedWithLoveDbContext(options.Options))
        {
            Assert.Null((await db.Set<AdministrativeSession>().AsNoTracking().SingleAsync()).RevokedAtUtc);
            await using var tx = await db.Database.BeginTransactionAsync();
            Assert.Equal(1, await db.Set<AdministrativeSession>().ExecuteDeleteAsync());
            foreach (var user in await db.Users.ToListAsync())
                user.SecurityStamp = Guid.NewGuid().ToString();
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        await using var restored = await StartAuthentication(certificate, initialize: false);
        using var replay = HttpsClient(restored, certificate, copy);
        await RejectedSession(replay, copy);
        await LoginAsEditor(replay);
    }
}
