using System.Net;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task RestoredRecoveryReconcilesPermissionsAndInvalidatesAllRestoredAccessOffline()
    {
        using var certificate = LoopbackCertificate();
        var backup = Path.Combine(temp.FullName, "before-recovery.db");
        var original = new CookieContainer();
        var copy = new CookieContainer();
        string code;
        string second;
        Dictionary<string, string?> stamps;
        await using (var app = await StartAuthentication(certificate))
        {
            var changes = app.Services.GetRequiredService<EditorialSecurityChanges>();
            Assert.True((await changes.SetPermissionAsync(Account, EditorialIdentity.Publish, true, default)).Succeeded);
            using var client = HttpsClient(app, certificate, original);
            await LoginAsEditor(client);
            CopyCookie(client.BaseAddress!, original, copy, AuthCookie);
            using var db = InitialDb();
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO Revisions(Id,AuthorId,CreatedAtUtc,DraftVersion,MiddayStarts,AfternoonStarts)
                VALUES ('history','synthetic-id','2025-01-01',1,690,900)
                """);
            code = await Issue(Recovery(app));
            second = await Issue(Recovery(app), "inactive-id");
            stamps = await db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.SecurityStamp);
            BackupSessions(InitialPath, backup);
            Assert.True(await Recovery(app).ResetAsync(Account, code, NewPassword));
            Assert.True(await Recovery(app).RevokeAsync("inactive-id"));
            Assert.True((await changes.SetPermissionAsync(Account, EditorialIdentity.Publish, false, default)).Succeeded);
            Assert.Empty(db.UserTokens);
            Assert.NotNull((await db.Set<AdministrativeSession>().SingleAsync()).RevokedAtUtc);
            await app.StopAsync();
        }

        // Copia SQLite consistente. Ningún servidor escucha durante la conciliación.
        BackupSessions(backup, InitialPath);
        host.Logging.ClearProviders();
        AdministratorProvisioning.Configure(host, Storage(), InitialPath);
        await using (var maintenance = host.Build())
        {
            await using var scope = maintenance.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
            Assert.True(ProvisioningDatabase.Preflight(db, InitialPath, initial: false));
            Assert.Null((await db.Set<AdministrativeSession>().AsNoTracking().SingleAsync()).RevokedAtUtc);
            Assert.Equal(2, await db.UserTokens.CountAsync());
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            await using (var transaction = await db.Database.BeginTransactionAsync())
            {
                // El registro independiente sintético solo autoriza edit para el titular.
                var revoked = await db.UserClaims.SingleAsync(c => c.UserId == Account
                    && c.ClaimType == EditorialIdentity.PermissionClaim && c.ClaimValue == EditorialIdentity.Publish);
                db.UserClaims.Remove(revoked);
                Assert.Equal(1, await db.Set<AdministrativeSession>().ExecuteDeleteAsync());
                Assert.Equal(2, await db.UserTokens.Where(t => t.LoginProvider == RecoveryTokenProvider.Name
                    && t.Name == RecoveryTokenProvider.Purpose).ExecuteDeleteAsync());
                foreach (var user in await db.Users.ToListAsync())
                    Assert.True((await users.UpdateSecurityStampAsync(user)).Succeeded);
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            db.ChangeTracker.Clear();
            Assert.Empty(db.UserTokens);
            Assert.Empty(db.Set<AdministrativeSession>());
            Assert.Equal(stamps.Count, await db.Users.CountAsync());
            foreach (var user in await db.Users.AsNoTracking().ToListAsync())
                Assert.True(stamps.ContainsKey(user.Id) && user.SecurityStamp != stamps[user.Id]);
            Assert.False((await db.Users.AsNoTracking().SingleAsync(u => u.Id == "inactive-id")).IsActive);
            var allowed = await db.UserClaims.AsNoTracking().SingleAsync();
            Assert.Equal(Account, allowed.UserId);
            Assert.Equal(EditorialIdentity.Edit, allowed.ClaimValue);
            Assert.Equal(Account, await db.Database.SqlQueryRaw<string>(
                "SELECT AuthorId AS Value FROM Revisions WHERE Id='history'").SingleAsync());
            var recovery = Recovery(maintenance);
            Assert.False(await recovery.ResetAsync(Account, code, WrongPassword));
            Assert.False(await recovery.ResetAsync("inactive-id", second, WrongPassword));
            // La copia también recuperó el hash anterior. Sustituirlo antes de reabrir.
            Assert.True(await recovery.ResetAsync(Account, await Issue(recovery), NewPassword));
            Assert.True(ProvisioningDatabase.Preflight(db, InitialPath, initial: false));
        }

        await using var restored = await StartAuthentication(certificate, initialize: false);
        using var replay = HttpsClient(restored, certificate, copy);
        await RejectedSession(replay, copy);
        var csrf = await RequestToken(replay);
        await Denied(replay, csrf, TestPassword);
        using var login = await Submit(replay, csrf, password: NewPassword);
        await CheckSession(login);
        Assert.Equal(HttpStatusCode.Forbidden, (await replay.GetAsync("/api/admin/probe/publish")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await replay.GetAsync("/api/admin/probe/edit")).StatusCode);
        Assert.Equal("{\"status\":\"ok\"}", await replay.GetStringAsync("/api/health"));
    }
}
