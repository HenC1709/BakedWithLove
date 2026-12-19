using System.Net;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private sealed class TicketClock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = new(2026, 12, 17, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly TicketClock ticketClock = new();
    private int cookieReads;

    private sealed class ObservedCookies(ICookieManager inner, Action read) : ICookieManager
    {
        public string? GetRequestCookie(HttpContext context, string key)
        {
            read();
            return inner.GetRequestCookie(context, key);
        }

        public void AppendResponseCookie(HttpContext context, string key, string? value, CookieOptions options) =>
            inner.AppendResponseCookie(context, key, value, options);

        public void DeleteCookie(HttpContext context, string key, CookieOptions options) =>
            inner.DeleteCookie(context, key, options);
    }

    private async Task<WebApplication> StartEditorialPipeline(bool https = true, bool configured = true,
        string? hours = null)
    {
        var storage = configured ? Storage() : null;
        if (storage != null)
            EditorialDataProtection.Initialize(storage);
        host.Environment.EnvironmentName = "Development";
        host.Configuration["Authentication:LifetimeHours"] = hours;
        host.Configuration["Storage:DatabasePath"] = Path.Combine(temp.FullName, "unused.db");
        host.Logging.ClearProviders();
        host.Services.AddEditorialDataProtection(storage);
        host.Services.AddDbContext<BakedWithLoveDbContext>(options =>
            SqliteStorage.Configure(options, host.Configuration["Storage:DatabasePath"]));
        host.Services.AddEditorialIdentity();
        host.Services.AddEditorialAuthentication(host.Configuration);
        host.Services.PostConfigure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme, options =>
        {
            options.TimeProvider = ticketClock;
            options.CookieManager = new ObservedCookies(options.CookieManager!, () => Interlocked.Increment(ref cookieReads));
        });
        var app = host.Build();
        if (https)
            app.Use((context, next) =>
            {
                context.Request.Scheme = "https";
                return next(context);
            });
        app.UseEditorialAuthentication();
        app.MapHealthEndpoints();
        app.MapEditorialAuthentication();
        app.MapGet("/probe", (HttpContext context) => context.User.Identity?.IsAuthenticated == true ? "private" : "public");
        app.MapGet("/api/auth/test-token", (HttpContext context, IAntiforgery csrf) =>
            Results.Text(csrf.GetAndStoreTokens(context).RequestToken!));
        app.MapPost("/api/auth/test-write", () => Results.NoContent());
        app.MapGet("/api/admin/test-identity", () => Results.NoContent()).RequireAuthorization();
        app.MapGet("/api/admin/test-permission", () => Results.NoContent()).RequireAuthorization(EditorialIdentity.Publish);
        app.MapPost("/api/auth/test-ticket", async (HttpContext context, SignInManager<ApplicationUser> signIn) =>
        {
            if (!File.Exists(host.Configuration["Storage:DatabasePath"]))
                await SeedSyntheticIdentity(app.Services);
            var user = await signIn.UserManager.FindByIdAsync("synthetic-id");
            var principal = await signIn.CreateUserPrincipalAsync(user!);
            await context.SignInAsync(IdentityConstants.ApplicationScheme, principal, new AuthenticationProperties
            {
                IsPersistent = true,
                AllowRefresh = true,
                ExpiresUtc = ticketClock.Now.AddDays(30)
            });
            return Results.NoContent();
        });
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        var monitor = app.Services.GetRequiredService<KeyRingAvailability>();
        monitor.Refresh();
        return app;
    }

    private static HttpClient Client(WebApplication app) =>
        new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false })
        { BaseAddress = new Uri(app.Urls.Single()) };

    private static string CheckCookie(HttpResponseMessage result, string name)
    {
        var cookie = Assert.Single(result.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith(name + "=", cookie);
        var flags = cookie.Split(';', StringSplitOptions.TrimEntries).Skip(1).Select(s => s.ToLowerInvariant()).ToArray();
        Assert.Contains("secure", flags);
        Assert.Contains("httponly", flags);
        Assert.Contains("path=/", flags);
        Assert.Contains("samesite=strict", flags);
        Assert.DoesNotContain(flags, s => s.StartsWith("domain=") || s.StartsWith("expires=") || s.StartsWith("max-age="));
        Assert.True(result.Headers.CacheControl?.NoStore);
        return cookie.Split(';')[0];
    }

    private static async Task<(string Cookie, string Token)> Token(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/test-token");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (CheckCookie(response, "__Host-BWL.Antiforgery"), await response.Content.ReadAsStringAsync());
    }

    private static async Task<string> Issue(HttpClient client)
    {
        var (cookie, token) = await Token(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/test-ticket");
        request.Headers.Add("Cookie", cookie);
        request.Headers.Add("X-CSRF-TOKEN", token);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        return CheckCookie(response, "__Host-BWL.Auth");
    }

    private static async Task CheckProblem(HttpResponseMessage response, int status, string code)
    {
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(status, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("title").GetString()));
    }

    [Fact]
    public async Task EditorialPipelineRegistersIdentityAndHeaderOnlyAntiforgery()
    {
        await using var app = await StartEditorialPipeline();
        using var scope = app.Services.CreateScope();
        var provider = scope.ServiceProvider;
        Assert.Equal(IdentityConstants.ApplicationScheme, provider.GetRequiredService<SignInManager<ApplicationUser>>().AuthenticationScheme);
        var cookies = provider.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);
        Assert.False(cookies.SlidingExpiration);
        Assert.Equal(TimeSpan.FromHours(8), cookies.ExpireTimeSpan);
        var csrf = provider.GetRequiredService<IOptions<AntiforgeryOptions>>().Value;
        Assert.Equal("X-CSRF-TOKEN", csrf.HeaderName);
        Assert.True(csrf.SuppressReadingTokenFromFormBody);
        Assert.False(File.Exists(host.Configuration["Storage:DatabasePath"]));
    }
}
