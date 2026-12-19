using System.Security.Cryptography;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Data.Sqlite;

namespace BakedWithLove.Api.Features.Authentication;

internal static class EditorialAccess
{
    internal static bool IsPrivate(HttpContext context) => context.GetEndpoint() != null
        && (context.Request.Path.StartsWithSegments("/api/auth")
            || context.Request.Path.StartsWithSegments("/api/admin"));

    internal static void UseEditorialAuthentication(this WebApplication app)
    {
        var availability = app.Services.GetRequiredService<KeyRingAvailability>();
        var lifetime = app.Services.GetRequiredService<EditorialLifetime>();
        app.UseRouting();
        app.Use(async (context, next) =>
        {
            if (!IsPrivate(context))
            {
                await next(context);
                return;
            }

            context.Response.OnStarting(() =>
            {
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers.Remove("Location");
                return Task.CompletedTask;
            });
            if (lifetime.Duration is null || availability.State != PrivateProtectionState.Available)
            {
                await Unavailable(context);
                return;
            }
            if (!context.Request.IsHttps)
            {
                await Problem(context, 400, "invalid_request");
                return;
            }

            try
            {
                await next(context);
            }
            catch (Exception error) when (!context.Response.HasStarted
                && error is CryptographicException or SqliteException or IOException or UnauthorizedAccessException)
            {
                context.Response.Clear();
                await Unavailable(context);
            }
        });

        app.UseLoginLimits();
        app.UseAuthentication();
        app.Use(async (context, next) =>
        {
            if (IsPrivate(context))
            {
                if (availability.State != PrivateProtectionState.Available)
                {
                    await Unavailable(context);
                    return;
                }
                if (context.Items.ContainsKey(typeof(EditorialSessionValidator)))
                {
                    await Problem(context, 401, "unauthenticated");
                    return;
                }
                var method = context.Request.Method;
                if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method))
                {
                    if (!await ValidToken(context))
                    {
                        if (availability.State != PrivateProtectionState.Available)
                            await Unavailable(context);
                        else
                            await Problem(context, 400, "invalid_csrf");
                        return;
                    }
                }
            }
            await next(context);
        });
        app.UseAuthorization();
    }

    private static async Task<bool> ValidToken(HttpContext context)
    {
        var tokens = context.Request.Headers[EditorialAuthentication.CsrfHeader];
        if (tokens.Count != 1 || string.IsNullOrWhiteSpace(tokens[0]))
            return false;
        try
        {
            await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context);
            return true;
        }
        catch (AntiforgeryValidationException)
        {
            return false;
        }
    }

    private static Task Unavailable(HttpContext context) => Problem(context, 503, "authentication_unavailable");

    internal static Task Problem(HttpContext context, int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code })
            .ExecuteAsync(context);
}
