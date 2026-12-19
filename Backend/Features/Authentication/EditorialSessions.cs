using System.Security.Claims;
using System.Security.Cryptography;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Features.Authentication;

internal sealed class InvalidEditorialIdentityException : Exception;

internal sealed class EditorialSessions(BakedWithLoveDbContext db, EditorialSessionValidator validator, EditorialLogin login)
{
    internal const string SessionClaim = "bwl:session";

    internal static string? Id(ClaimsPrincipal principal)
    {
        var claims = principal.FindAll(SessionClaim).Take(2).ToArray();
        return claims is [{ Value.Length: 64 }] ? claims[0].Value : null;
    }

    internal async Task StartAsync(CookieSigningInContext context)
    {
        var principal = context.Principal!;
        if (principal.Identity is not ClaimsIdentity identity || principal.HasClaim(c => c.Type == SessionClaim))
            throw new InvalidEditorialIdentityException();

        var cancellation = context.HttpContext.RequestAborted;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        if (!await validator.CanStartAsync(principal, cancellation))
            throw new InvalidEditorialIdentityException();
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)!;
        await login.ResetForSessionAsync(userId, cancellation);

        var issued = context.Options.TimeProvider!.GetUtcNow().ToUnixTimeSeconds();
        var session = new AdministrativeSession
        {
            Id = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)),
            UserId = userId,
            CreatedAtUtc = issued,
            ExpiresAtUtc = issued + (long)context.Options.ExpireTimeSpan.TotalSeconds
        };
        db.Add(session);
        await db.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);

        identity.AddClaim(new Claim(SessionClaim, session.Id));
        context.Properties.IssuedUtc = DateTimeOffset.FromUnixTimeSeconds(issued);
        context.Properties.ExpiresUtc = DateTimeOffset.FromUnixTimeSeconds(session.ExpiresAtUtc);
        context.Properties.AllowRefresh = false;
        context.Properties.IsPersistent = false;
        context.CookieOptions.Expires = null;
        context.CookieOptions.MaxAge = null;
    }

    internal async Task<bool> RevokeAsync(ClaimsPrincipal principal, DateTimeOffset expiry,
        TimeProvider clock, CancellationToken cancellation)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
        if (!await validator.IsCurrentAsync(principal, expiry, clock, cancellation))
            return false;

        var id = Id(principal);
        var owner = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var affected = await db.Set<AdministrativeSession>()
            .Where(row => row.Id == id && row.UserId == owner && row.RevokedAtUtc == null && row.ExpiresAtUtc > now)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.RevokedAtUtc, now), cancellation);
        if (affected != 1)
            return false;
        await transaction.CommitAsync(cancellation);
        return true;
    }
}
