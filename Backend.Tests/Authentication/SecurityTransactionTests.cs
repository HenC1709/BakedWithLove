using System.Data.Common;
using System.Security.Claims;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private sealed class WriterAttempt : DbTransactionInterceptor
    {
        internal TaskCompletionSource? Started { get; set; }

        public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync(
            DbConnection connection, TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result, CancellationToken cancellationToken = default)
        {
            Started?.TrySetResult();
            return ValueTask.FromResult(result);
        }
    }

    [Theory]
    [InlineData("grant")]
    [InlineData("remove")]
    [InlineData("password")]
    [InlineData("active")]
    public async Task SecurityTransactionRollsBackChangesAndStampTogether(string operation)
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var changes = app.Services.GetRequiredService<EditorialSecurityChanges>();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var original = await db.Users.AsNoTracking().SingleAsync(u => u.Id == Account);
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TRIGGER reject_stamp AFTER UPDATE OF SecurityStamp ON AspNetUsers
            WHEN NEW.SecurityStamp <> OLD.SecurityStamp
            BEGIN SELECT RAISE(ABORT, 'synthetic'); END;
            """);
        await Assert.ThrowsAsync<DbUpdateException>(() => operation switch
        {
            "grant" => changes.SetPermissionAsync(Account, "publish", true, default),
            "remove" => changes.SetPermissionAsync(Account, "edit", false, default),
            "password" => changes.ChangePasswordAsync(Account, TestPassword, NewPassword, default),
            _ => changes.SetActiveAsync(Account, false, default)
        });
        var after = await db.Users.AsNoTracking().SingleAsync(u => u.Id == Account);
        Assert.Equal(original.SecurityStamp, after.SecurityStamp);
        var passwordPreserved = original.PasswordHash == after.PasswordHash;
        Assert.True(passwordPreserved);
        Assert.True(after.IsActive);
        Assert.Equal("edit", (await db.UserClaims.SingleAsync(c => c.UserId == Account)).ClaimValue);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SecurityTransactionOrdersRevocationAndSyntheticWrite(bool revokeFirst)
    {
        using var certificate = LoopbackCertificate();
        var attempt = new WriterAttempt();
        await using var app = await StartAuthentication(certificate, interceptor: attempt);
        var changes = app.Services.GetRequiredService<EditorialSecurityChanges>();
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<BakedWithLoveDbContext>();
        var validator = services.GetRequiredService<EditorialSessionValidator>();
        var signIn = services.GetRequiredService<SignInManager<ApplicationUser>>();
        var user = await db.Users.SingleAsync(u => u.Id == Account);
        var ticket = await signIn.CreateUserPrincipalAsync(user);
        await db.Database.ExecuteSqlRawAsync("CREATE TABLE SyntheticWrites (Id INTEGER PRIMARY KEY)");
        Assert.True(await validator.IsCurrentAsync(ticket, default));
        Assert.True(ticket.HasClaim(EditorialIdentity.PermissionClaim, "edit"));

        if (revokeFirst)
            Assert.True((await changes.SetPermissionAsync(Account, "edit", false, default)).Succeeded);

        await using var transaction = await db.Database.BeginTransactionAsync();
        var authorized = await validator.IsCurrentAsync(ticket, default)
            && ticket.HasClaim(EditorialIdentity.PermissionClaim, "edit");
        Task<IdentityResult>? revocation = null;
        if (!revokeFirst)
        {
            attempt.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
            revocation = Task.Run(() => changes.SetPermissionAsync(Account, "edit", false, default));
            await attempt.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(revocation.IsCompleted);
        }

        if (authorized)
        {
            await db.Database.ExecuteSqlRawAsync("INSERT INTO SyntheticWrites VALUES (1)");
            await transaction.CommitAsync();
        }
        else
            await transaction.RollbackAsync();

        if (revocation != null)
            Assert.True((await revocation).Succeeded);
        Assert.Equal(revokeFirst ? 0 : 1,
            await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM SyntheticWrites").SingleAsync());
        Assert.False(await validator.IsCurrentAsync(ticket, default));
    }

    [Fact]
    public async Task SecurityTransactionRejectsMissingStampUnknownPermissionAndWrongPassword()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        using var scope = app.Services.CreateScope();
        var validator = scope.ServiceProvider.GetRequiredService<EditorialSessionValidator>();
        var incomplete = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Account)], "test"));
        Assert.False(await validator.IsCurrentAsync(incomplete, default));
        var changes = app.Services.GetRequiredService<EditorialSecurityChanges>();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var original = await db.Users.Where(u => u.Id == Account).Select(u => u.SecurityStamp).SingleAsync();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            changes.SetPermissionAsync(Account, "unknown", true, default));
        Assert.False((await changes.ChangePasswordAsync(Account, "incorrect", NewPassword, default)).Succeeded);
        Assert.Equal(original, await db.Users.Where(u => u.Id == Account).Select(u => u.SecurityStamp).SingleAsync());
    }
}
