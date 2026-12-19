using System.Security.Claims;
using System.Text.Json;
using BakedWithLove.Api.Data;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BakedWithLove.Api.Features.Authentication;

internal static class AuthenticationEndpoints
{
    private sealed record Credentials(string? UserName, string? Password);
    private sealed record Session(string UserId, string[] Permissions);

    internal static void MapEditorialAuthentication(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth");
        group.MapGet("/antiforgery", (HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            return Results.Ok(new { tokens.RequestToken });
        }).AllowAnonymous();
        group.MapPost("/login", Login).AllowAnonymous();
        group.MapGet("/session", (HttpContext context) => CurrentSession(context.User)).RequireAuthorization();
        group.MapPost("/logout", Logout).RequireAuthorization();
    }

    private static async Task<IResult> Login(HttpContext context, SignInManager<ApplicationUser> signIn,
        IOptions<AntiforgeryOptions> options, IConfiguration configuration)
    {
        if (!context.Request.HasJsonContentType())
            return Error(400, "invalid_request");

        Credentials? credentials;
        try
        {
            credentials = await context.Request.ReadFromJsonAsync<Credentials>(context.RequestAborted);
        }
        catch (JsonException)
        {
            return Error(400, "invalid_request");
        }

        if (string.IsNullOrWhiteSpace(credentials?.UserName) || string.IsNullOrEmpty(credentials.Password))
            return Error(400, "invalid_request");

        if (!File.Exists(SqliteStorage.ResolvePath(configuration["Storage:DatabasePath"])))
            return Error(503, "authentication_unavailable");

        try
        {
            var user = await signIn.UserManager.FindByNameAsync(credentials.UserName);
            if (user is not { IsActive: true, TwoFactorEnabled: false })
                return Error(401, "unauthenticated");

            var result = await signIn.CheckPasswordSignInAsync(user, credentials.Password, lockoutOnFailure: false);
            if (!result.Succeeded)
                return Error(401, "unauthenticated");

            var principal = await signIn.CreateUserPrincipalAsync(user);
            await context.SignInAsync(IdentityConstants.ApplicationScheme, principal,
                new AuthenticationProperties { IsPersistent = false });
            DeleteAntiforgeryCookie(context, options.Value);
            return CurrentSession(principal);
        }
        catch (InvalidEditorialIdentityException)
        {
            return Error(401, "unauthenticated");
        }
        catch (Exception error) when (error is SqliteException or DbUpdateException)
        {
            return Error(503, "authentication_unavailable");
        }
    }

    private static IResult CurrentSession(ClaimsPrincipal principal)
    {
        var id = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(id))
            return Error(401, "unauthenticated");

        var permissions = principal.FindAll(EditorialIdentity.PermissionClaim)
            .Select(claim => claim.Value)
            .Where(EditorialIdentity.IsPermission)
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        return Results.Ok(new Session(id, permissions));
    }

    private static async Task<IResult> Logout(HttpContext context, IOptions<AntiforgeryOptions> options,
        EditorialSessions sessions, IOptionsMonitor<CookieAuthenticationOptions> cookies)
    {
        var ticket = await context.AuthenticateAsync(EditorialAuthentication.Scheme);
        var clock = cookies.Get(EditorialAuthentication.Scheme).TimeProvider!;
        if (ticket.Properties?.ExpiresUtc is not { } expiry ||
            !await sessions.RevokeAsync(context.User, expiry, clock, context.RequestAborted))
            return Error(401, "unauthenticated");
        await context.SignOutAsync(IdentityConstants.ApplicationScheme);
        DeleteAntiforgeryCookie(context, options.Value);
        return Results.NoContent();
    }

    private static void DeleteAntiforgeryCookie(HttpContext context, AntiforgeryOptions options) =>
        context.Response.Cookies.Delete(options.Cookie.Name!, options.Cookie.Build(context));

    private static IResult Error(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
