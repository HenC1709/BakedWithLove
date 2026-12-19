using System.Net;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private const string WrongPassword = "other synthetic password";

    private static async Task Denied(HttpClient client, string token, string password = WrongPassword)
    {
        using var result = await Submit(client, token, password: password);
        await CheckProblem(result, 401, "unauthenticated");
        Assert.False(result.Headers.Contains("Set-Cookie"));
        Assert.False(result.Headers.Contains("Retry-After"));
    }

    private static Task<ApplicationUser> AccountState(BakedWithLoveDbContext db) =>
        db.Users.AsNoTracking().SingleAsync(u => u.Id == Account);

    [Fact]
    public async Task LockoutWinningBeforeSessionCommitRejectsAlreadyVerifiedPassword()
    {
        using var certificate = LoopbackCertificate();
        var attempt = new WriterAttempt();
        await using var app = await StartAuthentication(certificate, interceptor: attempt);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.UserManager<ApplicationUser>>();
        using var client = HttpsClient(app, certificate, new CookieContainer());
        var token = await RequestToken(client);
        await db.Users.Where(u => u.Id == Account).ExecuteUpdateAsync(set => set.SetProperty(u => u.AccessFailedCount, 4));
        await using var writer = await db.Database.BeginTransactionAsync();
        attempt.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var login = Submit(client, token);
        await attempt.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(login.IsCompleted);
        var account = await db.Users.SingleAsync(u => u.Id == Account);
        Assert.True((await users.AccessFailedAsync(account)).Succeeded);
        await writer.CommitAsync();
        using var result = await login;
        await CheckProblem(result, 401, "unauthenticated");
        Assert.False(result.Headers.Contains("Set-Cookie"));
        Assert.True((await AccountState(db)).LockoutEnd > DateTimeOffset.UtcNow);
        Assert.Empty(db.Set<AdministrativeSession>());
    }

    [Fact]
    public async Task LockoutCountsLengthFailuresWithoutTruncatingAndRejectsDisabledLockout()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var changes = app.Services.GetRequiredService<EditorialSecurityChanges>();
        var password = new string('a', 127) + " ";
        Assert.True((await changes.ChangePasswordAsync(Account, TestPassword, password, default)).Succeeded);
        using var client = HttpsClient(app, certificate, new CookieContainer());
        var token = await RequestToken(client);
        await Denied(client, token, password + "x");
        await Denied(client, token, password.TrimEnd());
        await Denied(client, token, "short");
        Assert.Equal(3, (await AccountState(db)).AccessFailedCount);
        await db.Users.Where(u => u.Id == Account).ExecuteUpdateAsync(set => set.SetProperty(u => u.LockoutEnabled, false));
        await Denied(client, token, password);
        Assert.Empty(db.Set<AdministrativeSession>());
    }

    private static async Task ConcurrentDenial(HttpClient client, string token)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var result = await Submit(client, token, password: WrongPassword);
            if (result.StatusCode != HttpStatusCode.TooManyRequests)
            {
                await CheckProblem(result, 401, "unauthenticated");
                Assert.False(result.Headers.Contains("Set-Cookie"));
                Assert.False(result.Headers.Contains("Retry-After"));
                return;
            }
            await CheckProblem(result, 429, "rate_limited");
            Assert.Equal(TimeSpan.FromSeconds(1), result.Headers.RetryAfter?.Delta);
            await Task.Delay(TimeSpan.FromSeconds(1));
        }
        Assert.Fail("No se admitió la solicitud después de dos reintentos.");
    }

    [Fact]
    public async Task LockoutSerializesFailuresWithoutExtendingOrRevokingSessions()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate, trustedProxy: "127.0.0.1");
        using var live = HttpsClient(app, certificate, new CookieContainer());
        await LoginAsEditor(live);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var stamp = (await AccountState(db)).SecurityStamp;
        using var client = HttpsClient(app, certificate, new CookieContainer());
        var token = await RequestToken(client);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.1");
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ConcurrentDenial(client, token)));
        var fourth = await AccountState(db);
        Assert.Equal(4, fourth.AccessFailedCount);
        Assert.Null(fourth.LockoutEnd);

        var earliest = DateTimeOffset.UtcNow.AddMinutes(15);
        client.DefaultRequestHeaders.Remove("X-Forwarded-For");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.2");
        await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => ConcurrentDenial(client, token)));
        var locked = await AccountState(db);
        Assert.Equal(0, locked.AccessFailedCount);
        Assert.InRange(locked.LockoutEnd!.Value, earliest, DateTimeOffset.UtcNow.AddMinutes(15));
        await Denied(client, token, TestPassword);
        await Denied(client, token);
        var later = await AccountState(db);
        Assert.Equal(locked.LockoutEnd, later.LockoutEnd);
        Assert.Equal(0, later.AccessFailedCount);
        Assert.Equal(stamp, later.SecurityStamp);
        using var active = await live.GetAsync(SessionPath);
        await CheckSession(active);
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
        Assert.Single(db.Set<AdministrativeSession>());

        // Representar un plazo ya cumplido sin esperar quince minutos reales.
        var past = DateTimeOffset.UtcNow.AddMinutes(-1);
        client.DefaultRequestHeaders.Remove("X-Forwarded-For");
        await db.Users.Where(u => u.Id == Account).ExecuteUpdateAsync(s => s.SetProperty(u => u.LockoutEnd, past));
        await Denied(client, token);
        Assert.Equal(1, (await AccountState(db)).AccessFailedCount);
        using var success = await Submit(client, token);
        await CheckSession(success);
        Assert.Equal(0, (await AccountState(db)).AccessFailedCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LockoutRollbackDoesNotLoseFailuresOrIssueCookies(bool correct)
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        using var client = HttpsClient(app, certificate, new CookieContainer());
        var token = await RequestToken(client);
        for (var i = 0; i < 4; i++)
            await Denied(client, token);
        if (correct)
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER fail_attempt AFTER INSERT ON AdministrativeSessions
                BEGIN SELECT RAISE(ABORT, 'synthetic'); END;
                """);
        else
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER fail_attempt AFTER UPDATE OF LockoutEnd ON AspNetUsers
                BEGIN SELECT RAISE(ABORT, 'synthetic'); END;
                """);
        using var failed = await Submit(client, token, password: correct ? TestPassword : WrongPassword);
        await CheckProblem(failed, 503, "authentication_unavailable");
        Assert.False(failed.Headers.Contains("Set-Cookie"));
        var unchanged = await AccountState(db);
        Assert.Equal(4, unchanged.AccessFailedCount);
        Assert.Null(unchanged.LockoutEnd);
        Assert.Empty(db.Set<AdministrativeSession>());
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_attempt");
        using var retry = await Submit(client, token, password: correct ? TestPassword : WrongPassword);
        Assert.Equal(correct ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, retry.StatusCode);
        var saved = await AccountState(db);
        Assert.Equal(0, saved.AccessFailedCount);
        Assert.Equal(!correct, saved.LockoutEnd.HasValue);
    }
}
