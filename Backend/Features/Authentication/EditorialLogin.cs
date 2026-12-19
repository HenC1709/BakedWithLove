using BakedWithLove.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Features.Authentication;

internal sealed class EditorialLogin(BakedWithLoveDbContext db, UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn, SyntheticPassword synthetic)
{
    private async Task<bool> EligibleAsync(ApplicationUser? user) =>
        user is { IsActive: true, TwoFactorEnabled: false, LockoutEnabled: true, PasswordHash: not null }
        && await signIn.CanSignInAsync(user) && !await users.IsLockedOutAsync(user);

    internal async Task<ApplicationUser?> VerifyAsync(string name, string password, CancellationToken cancellation)
    {
        var user = await users.FindByNameAsync(name);
        var eligible = await EligibleAsync(user);
        var validLength = EditorialPassword.ValidLength(password);
        if (!eligible || !validLength)
            synthetic.Verify(users.PasswordHasher, validLength ? password : string.Empty);
        else if (await users.CheckPasswordAsync(user!, password))
            return user;

        if (eligible)
            await RecordFailureAsync(user!, cancellation);
        return null;
    }

    private async Task RecordFailureAsync(ApplicationUser user, CancellationToken cancellation)
    {
        var stamp = user.SecurityStamp;
        var name = user.NormalizedUserName;
        // SQLite adquiere el turno de escritura antes de releer el contador.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        await db.Entry(user).ReloadAsync(cancellation);
        if (db.Entry(user).State == EntityState.Detached || user.SecurityStamp != stamp
            || user.NormalizedUserName != name || !await EligibleAsync(user))
            return;

        EnsureSaved(await users.AccessFailedAsync(user));
        await transaction.CommitAsync(cancellation);
    }

    // Comparte la transacción del alta. Bloquear el login no revoca tickets existentes.
    internal async Task ResetForSessionAsync(string id, CancellationToken cancellation)
    {
        var user = await users.FindByIdAsync(id);
        if (user == null)
            throw new InvalidEditorialIdentityException();
        await db.Entry(user).ReloadAsync(cancellation);
        if (db.Entry(user).State == EntityState.Detached || !await EligibleAsync(user))
            throw new InvalidEditorialIdentityException();
        if (user.AccessFailedCount != 0)
            EnsureSaved(await users.ResetAccessFailedCountAsync(user));
    }

    private static void EnsureSaved(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new DbUpdateException("No se pudo confirmar el estado de acceso.");
    }
}
