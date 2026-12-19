using System.Security.Claims;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BakedWithLove.Api.Features.Authentication;

internal sealed class EditorialSessionValidator(BakedWithLoveDbContext db, IOptions<IdentityOptions> options)
{
    internal Task<bool> CanStartAsync(ClaimsPrincipal principal, CancellationToken cancellation) =>
        MatchesAsync(principal, null, 0, 0, cancellation);

    internal async Task<bool> IsCurrentAsync(ClaimsPrincipal principal, DateTimeOffset expiry,
        TimeProvider clock, CancellationToken cancellation)
    {
        var session = EditorialSessions.Id(principal);
        var now = clock.GetUtcNow();
        return session != null && expiry > now
            && await MatchesAsync(principal, session, now.ToUnixTimeSeconds(), expiry.ToUnixTimeSeconds(), cancellation)
            && expiry > clock.GetUtcNow();
    }

    private async Task<bool> MatchesAsync(ClaimsPrincipal principal, string? session, long now, long expiry,
        CancellationToken cancellation)
    {
        var types = options.Value.ClaimsIdentity;
        var id = principal.FindFirstValue(types.UserIdClaimType);
        var stamp = principal.FindFirstValue(types.SecurityStampClaimType);
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(stamp))
            return false;

        if (!File.Exists(db.Database.GetDbConnection().DataSource))
            throw new IOException("Almacén de identidad no disponible.");

        var users = db.Users.Where(user => user.Id == id);
        if (session != null)
            users = users.Where(user => db.Set<AdministrativeSession>().Any(row =>
                row.Id == session && row.UserId == user.Id && row.RevokedAtUtc == null
                && row.CreatedAtUtc <= now && row.ExpiresAtUtc == expiry));
        var account = await users.AsNoTracking().AsSingleQuery()
            .Select(user => new
            {
                user.IsActive,
                user.SecurityStamp,
                Permissions = db.UserClaims
                    .Where(claim => claim.UserId == user.Id && claim.ClaimType == EditorialIdentity.PermissionClaim)
                    .Select(claim => claim.ClaimValue).ToList()
            }).SingleOrDefaultAsync(cancellation);

        if (account is not { IsActive: true } || account.SecurityStamp != stamp)
            return false;

        var current = account.Permissions.OfType<string>().Where(EditorialIdentity.IsPermission)
            .ToHashSet(StringComparer.Ordinal);
        return current.SetEquals(principal.FindAll(EditorialIdentity.PermissionClaim).Select(c => c.Value));
    }

    internal static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        context.ShouldRenew = false;
        var http = context.HttpContext;
        var validator = http.RequestServices.GetRequiredService<EditorialSessionValidator>();
        if (context.Principal is { } principal && context.Properties.ExpiresUtc is { } expiry
            && await validator.IsCurrentAsync(principal, expiry, context.Options.TimeProvider!, http.RequestAborted))
            return;

        context.RejectPrincipal();
        http.Items[typeof(EditorialSessionValidator)] = true;
        context.Options.CookieManager.DeleteCookie(http, context.Options.Cookie.Name!, context.Options.Cookie.Build(http));
    }
}
