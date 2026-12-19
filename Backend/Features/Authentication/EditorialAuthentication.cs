using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;

namespace BakedWithLove.Api.Features.Authentication;

internal static class EditorialAuthentication
{
    internal static readonly string Scheme = IdentityConstants.ApplicationScheme;
    internal const string CsrfHeader = "X-CSRF-TOKEN";

    internal static void AddEditorialAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var hours = configuration["Authentication:LifetimeHours"] ?? "8";
        var valid = int.TryParse(hours, out var value) && value > 0
            && value < (DateTimeOffset.MaxValue - DateTimeOffset.UtcNow).TotalHours;
        services.AddSingleton(new EditorialLifetime(valid ? TimeSpan.FromHours(value) : null));
        services.AddScoped<EditorialSessions>();
        services.AddLoginLimits(configuration);
        services.AddSingleton<IAntiforgeryAdditionalDataProvider, SessionAntiforgery>();
        services.AddAuthentication(Scheme).AddCookie(Scheme, options =>
        {
            ConfigureCookie(options.Cookie, "__Host-BWL.Auth");
            options.CookieManager = new EditorialCookieManager();
            options.SlidingExpiration = false;
            options.ExpireTimeSpan = valid ? TimeSpan.FromHours(value) : TimeSpan.Zero;
            options.Events = new CookieAuthenticationEvents
            {
                OnSigningIn = context => context.HttpContext.RequestServices
                    .GetRequiredService<EditorialSessions>().StartAsync(context),
                OnValidatePrincipal = EditorialSessionValidator.ValidateAsync,
                OnRedirectToLogin = context => EditorialAccess.Problem(context.HttpContext, 401, "unauthenticated"),
                OnRedirectToAccessDenied = context => EditorialAccess.Problem(context.HttpContext, 403, "forbidden"),
                OnRedirectToReturnUrl = _ => Task.CompletedTask
            };
        });
        services.AddAntiforgery(options =>
        {
            ConfigureCookie(options.Cookie, "__Host-BWL.Antiforgery");
            options.HeaderName = CsrfHeader;
            options.SuppressReadingTokenFromFormBody = true;
        });
    }

    private static void ConfigureCookie(CookieBuilder cookie, string name)
    {
        cookie.Name = name;
        cookie.HttpOnly = true;
        cookie.SecurePolicy = CookieSecurePolicy.Always;
        cookie.SameSite = SameSiteMode.Strict;
        cookie.Path = "/";
        cookie.Domain = null;
        cookie.MaxAge = null;
    }

    private sealed class EditorialCookieManager : ICookieManager
    {
        private readonly ChunkingCookieManager cookies = new();

        public string? GetRequestCookie(HttpContext context, string key) =>
            EditorialAccess.IsPrivate(context) ? cookies.GetRequestCookie(context, key) : null;

        public void AppendResponseCookie(HttpContext context, string key, string? value, CookieOptions options) =>
            cookies.AppendResponseCookie(context, key, value, options);

        public void DeleteCookie(HttpContext context, string key, CookieOptions options) =>
            cookies.DeleteCookie(context, key, options);
    }
}

internal sealed record EditorialLifetime(TimeSpan? Duration);
