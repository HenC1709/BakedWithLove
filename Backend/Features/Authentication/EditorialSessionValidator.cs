using System.Security.Claims;
using BakedWithLove.Api.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BakedWithLove.Api.Features.Authentication;

internal sealed class EditorialSessionValidator(BakedWithLoveDbContext db, IOptions<IdentityOptions> options)
{
    internal async Task<bool> IsCurrentAsync(ClaimsPrincipal principal, CancellationToken cancellation)
    {
        var types = options.Value.ClaimsIdentity;
        var id = principal.FindFirstValue(types.UserIdClaimType);
        var stamp = principal.FindFirstValue(types.SecurityStampClaimType);
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(stamp))
            return false;

        if (!File.Exists(db.Database.GetDbConnection().DataSource))
            throw new IOException("Almacén de identidad no disponible.");

        var account = await db.Users.AsNoTracking().AsSingleQuery()
            .Where(user => user.Id == id)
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
            && expiry > context.Options.TimeProvider!.GetUtcNow()
            && await validator.IsCurrentAsync(principal, http.RequestAborted)
            && expiry > context.Options.TimeProvider.GetUtcNow())
            return;

        context.RejectPrincipal();
        http.Items[typeof(EditorialSessionValidator)] = true;
        context.Options.CookieManager.DeleteCookie(http, context.Options.Cookie.Name!, context.Options.Cookie.Build(http));
    }
}
