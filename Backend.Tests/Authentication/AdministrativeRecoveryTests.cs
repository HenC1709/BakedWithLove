using System.Net;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static AdministrativeRecovery Recovery(WebApplication app) =>
        app.Services.GetRequiredService<AdministrativeRecovery>();

    private sealed class RecoveryLogs : ILoggerProvider
    {
        private readonly DiagnosticLog log = new();
        public ILogger CreateLogger(string categoryName) => log;
        public void Dispose() { }
        internal string Read() => string.Join('\n', log.Messages);
    }

    [Fact]
    public async Task RecoveryKeepsSecretsOutOfLogsIncludingPersistenceErrors()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var logs = new RecoveryLogs();
        app.Services.GetRequiredService<ILoggerFactory>().AddProvider(logs);
        var recovery = Recovery(app);
        var code = await Issue(recovery);
        using var db = InitialDb();
        var before = await AccountState(db);
        var stored = (await db.UserTokens.AsNoTracking().SingleAsync()).Value!;
        Assert.False(await recovery.ResetAsync(Account, WrongPassword, NewPassword));
        await db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER Fault AFTER DELETE ON AspNetUserTokens BEGIN SELECT RAISE(ABORT,'synthetic-fault'); END");
        Assert.False(await recovery.ResetAsync(Account, code, NewPassword));
        await db.Database.ExecuteSqlRawAsync("DROP TRIGGER Fault");
        Assert.True(await recovery.ResetAsync(Account, code, NewPassword));
        var after = await AccountState(db);
        var output = logs.Read();
        Assert.True(output.Contains("synthetic-fault", StringComparison.Ordinal));
        string[] secrets = [code, TestPassword, WrongPassword, NewPassword, stored, before.PasswordHash!,
            after.PasswordHash!, before.SecurityStamp!, after.SecurityStamp!];
        var leaked = secrets.Any(s => output.Contains(s, StringComparison.Ordinal));
        Assert.False(leaked, "Datos sensibles detectados durante la recuperación.");
    }

    private static async Task<string> Issue(AdministrativeRecovery recovery, string id = Account)
    {
        var code = await recovery.IssueAsync(id);
        Assert.True(code is { Length: 22 } && code.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'));
        return code;
    }

    [Fact]
    public async Task RecoveryRequiresOrdinaryLoginAndRejectsBothSessionsAndCopy()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        using var db = InitialDb();
        var computer = new CookieContainer();
        var phone = new CookieContainer();
        var copy = new CookieContainer();
        using var first = HttpsClient(app, certificate, computer);
        using var second = HttpsClient(app, certificate, phone);
        using var replay = HttpsClient(app, certificate, copy);
        await LoginAsEditor(first);
        await LoginAsEditor(second);
        CopyCookie(first.BaseAddress!, computer, copy, AuthCookie);
        var before = await AccountState(db);
        var recovery = Recovery(app);
        var code = await Issue(recovery);
        var row = await db.UserTokens.AsNoTracking().SingleAsync();
        Assert.False(row.Value!.Contains(code, StringComparison.Ordinal));
        Assert.False(await recovery.ResetAsync(Account, code, "short"));
        Assert.False(await recovery.ResetAsync(Account, code, new string('x', 129)));
        Assert.False(await recovery.ResetAsync(Account, code, TestPassword));
        Assert.True(await recovery.ResetAsync(Account, code, NewPassword));
        Assert.False(await recovery.ResetAsync(Account, code, WrongPassword));
        var after = await AccountState(db);
        Assert.True(after.SecurityStamp != before.SecurityStamp && after.Id == before.Id && after.IsActive);
        Assert.Empty(db.UserTokens);
        Assert.Equal(2, await db.Set<AdministrativeSession>().CountAsync());
        Assert.All(db.Set<AdministrativeSession>(), s => Assert.NotNull(s.RevokedAtUtc));
        await RejectedSession(first, computer);
        await RejectedSession(second, phone);
        await RejectedSession(replay, copy);
        var csrf = await RequestToken(first);
        await Denied(first, csrf, TestPassword);
        using var login = await Submit(first, csrf, password: NewPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var session = await first.GetAsync(SessionPath);
        await CheckSession(session);
    }

    [Theory]
    [InlineData("locked-id", true)]
    [InlineData("inactive-id", false)]
    public async Task RecoveryResetsLockoutButKeepsActivationAndClaims(string id, bool active)
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        using var db = InitialDb();
        await db.Users.Where(u => u.Id == id).ExecuteUpdateAsync(set => set.SetProperty(u => u.AccessFailedCount, 4));
        db.UserClaims.Add(new IdentityUserClaim<string>
        {
            UserId = id,
            ClaimType = EditorialIdentity.PermissionClaim,
            ClaimValue = EditorialIdentity.Publish
        });
        await db.SaveChangesAsync();
        var recovery = Recovery(app);
        Assert.True(await recovery.ResetAsync(id, await Issue(recovery, id), NewPassword));
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == id);
        Assert.Equal(active, user.IsActive);
        Assert.True(user.LockoutEnabled && user.LockoutEnd == null && user.AccessFailedCount == 0);
        Assert.Equal("publish", (await db.UserClaims.AsNoTracking().SingleAsync(c => c.UserId == id)).ClaimValue);
        using var client = HttpsClient(app, certificate, new CookieContainer());
        using var login = await Submit(client, await RequestToken(client), name: user.UserName!, password: NewPassword);
        Assert.Equal(active ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Theory]
    [InlineData(899, true)]
    [InlineData(900, false)]
    [InlineData(-1, false)]
    public async Task RecoveryEnforcesAbsoluteTime(int seconds, bool accepted)
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var recovery = new AdministrativeRecovery(app.Services.GetRequiredService<IServiceScopeFactory>(), ticketClock);
        var code = await Issue(recovery);
        ticketClock.Now = ticketClock.Now.AddSeconds(seconds);
        Assert.Equal(accepted, await recovery.ResetAsync(Account, code, NewPassword));
        using var db = InitialDb();
        Assert.Empty(db.UserTokens);
    }

    [Fact]
    public async Task RecoveryReplacesRevokesAndIsolatesAccounts()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var recovery = Recovery(app);
        Assert.Null(await recovery.IssueAsync("missing"));
        var previous = await Issue(recovery);
        var current = await Issue(recovery);
        var other = await Issue(recovery, "locked-id");
        using var db = InitialDb();
        Assert.Equal(2, await db.UserTokens.CountAsync());
        Assert.False(await recovery.ResetAsync(Account, previous, NewPassword));
        Assert.False(await recovery.ResetAsync(Account, other, NewPassword));
        Assert.True(await recovery.RevokeAsync(Account));
        Assert.False(await recovery.ResetAsync(Account, current, NewPassword));
        Assert.True(await recovery.ResetAsync("locked-id", other, NewPassword));
        Assert.Empty(db.UserTokens);
    }

    [Fact]
    public async Task RecoveryRejectsChangedStampAlteredRecordAndUnscopedIdentityReset()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var recovery = Recovery(app);
        var original = await Issue(recovery);
        using var scope = app.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = (await users.FindByIdAsync(Account))!;
        Assert.False((await users.ResetPasswordAsync(user, original, NewPassword)).Succeeded);
        Assert.True((await users.UpdateSecurityStampAsync(user)).Succeeded);
        Assert.False(await recovery.ResetAsync(Account, original, NewPassword));
        var next = await Issue(recovery);
        using var db = InitialDb();
        await db.UserTokens.ExecuteUpdateAsync(set => set.SetProperty(t => t.Value, "invalid"));
        Assert.False(await recovery.ResetAsync(Account, next, NewPassword));
        Assert.True(await users.CheckPasswordAsync(user, TestPassword));
        Assert.True(await recovery.RevokeAsync(Account));
    }
}
