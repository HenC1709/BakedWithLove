using BakedWithLove.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Features.Authentication;

internal sealed class EditorialSecurityChanges(IServiceScopeFactory scopes)
{
    internal Task<IdentityResult> SetActiveAsync(string id, bool active, CancellationToken cancellation) =>
        ChangeAsync(id, (_, users, user) =>
        {
            if (user.IsActive == active)
                return Task.FromResult(IdentityResult.Success);
            user.IsActive = active;
            return users.UpdateSecurityStampAsync(user);
        }, cancellation);

    internal Task<IdentityResult> SetPermissionAsync(string id, string permission, bool granted,
        CancellationToken cancellation)
    {
        if (!EditorialIdentity.IsPermission(permission))
            throw new ArgumentOutOfRangeException(nameof(permission));

        return ChangeAsync(id, async (db, users, user) =>
        {
            var existing = await db.UserClaims.Where(claim => claim.UserId == id
                && claim.ClaimType == EditorialIdentity.PermissionClaim && claim.ClaimValue == permission)
                .ToListAsync(cancellation);
            if (granted == (existing.Count > 0))
                return IdentityResult.Success;
            if (granted)
                db.UserClaims.Add(new IdentityUserClaim<string>
                {
                    UserId = id,
                    ClaimType = EditorialIdentity.PermissionClaim,
                    ClaimValue = permission
                });
            else
                db.UserClaims.RemoveRange(existing);
            return await users.UpdateSecurityStampAsync(user);
        }, cancellation);
    }

    internal Task<IdentityResult> ChangePasswordAsync(string id, string currentPassword, string newPassword,
        CancellationToken cancellation) =>
        ChangeAsync(id, (_, users, user) => users.ChangePasswordAsync(user, currentPassword, newPassword), cancellation);

    private async Task<IdentityResult> ChangeAsync(string id,
        Func<BakedWithLoveDbContext, UserManager<ApplicationUser>, ApplicationUser, Task<IdentityResult>> change,
        CancellationToken cancellation)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        if (!File.Exists(db.Database.GetDbConnection().DataSource))
            throw new IOException("Almacén de identidad no disponible.");

        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == id, cancellation);
        if (user is null)
            return IdentityResult.Failed(new IdentityError { Code = "account_not_found" });

        var result = await change(db, users, user);
        if (result.Succeeded)
        {
            await db.SaveChangesAsync(cancellation);
            await transaction.CommitAsync(cancellation);
        }
        return result;
    }
}
