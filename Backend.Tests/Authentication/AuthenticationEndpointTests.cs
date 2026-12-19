using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private const string AuthCookie = "__Host-BWL.Auth";
    private const string CsrfCookie = "__Host-BWL.Antiforgery";

    private static async Task<string> RequestToken(HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/antiforgery");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        CheckCookie(response, CsrfCookie);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("requestToken").GetString()!;
    }

    private static async Task<HttpResponseMessage> Submit(HttpClient client, string? token, bool logout = false,
        string name = "synthetic", string password = TestPassword)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, logout ? "/api/auth/logout" : "/api/auth/login");
        if (token != null)
            request.Headers.Add("X-CSRF-TOKEN", token);
        if (!logout)
            request.Content = JsonContent.Create(new { userName = name, password });
        return await client.SendAsync(request);
    }

    private static async Task CheckSession(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Null(response.Headers.Location);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, body.EnumerateObject().Count());
        Assert.Equal("synthetic-id", body.GetProperty("userId").GetString());
        Assert.Equal("edit", Assert.Single(body.GetProperty("permissions").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task TlsLoginAndLogoutRequireNewTokensAndRejectCopiedTicketImmediately()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var cookies = new CookieContainer();
        using var client = HttpsClient(app, certificate, cookies);
        var origin = client.BaseAddress!;
        using var missing = await Submit(client, null);
        await CheckProblem(missing, 400, "invalid_csrf");
        var anonymous = await RequestToken(client);
        using var login = await Submit(client, anonymous);
        await CheckSession(login);
        Assert.Null(cookies.GetCookies(origin)[CsrfCookie]);
        var auth = cookies.GetCookies(origin)[AuthCookie]!;
        Assert.True(auth.HttpOnly && auth.Secure && auth.Expires == DateTime.MinValue);
        var copy = new CookieContainer();
        copy.Add(origin, new Cookie(AuthCookie, auth.Value, "/") { Secure = true, HttpOnly = true });
        var current = await RequestToken(client);
        Assert.NotEqual(anonymous, current);
        using var stale = await Submit(client, anonymous, logout: true);
        await CheckProblem(stale, 400, "invalid_csrf");
        using var absent = await Submit(client, null, logout: true);
        await CheckProblem(absent, 400, "invalid_csrf");
        using var active = await client.GetAsync("/api/auth/session");
        await CheckSession(active);
        using var logout = await Submit(client, current, logout: true);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.True(logout.Headers.CacheControl?.NoStore);
        Assert.Empty(cookies.GetCookies(origin));
        using var loggedOut = await client.GetAsync("/api/auth/session");
        await CheckProblem(loggedOut, 401, "unauthenticated");
        var fresh = await RequestToken(client);
        Assert.NotEqual(current, fresh);
        using var previous = await Submit(client, current);
        await CheckProblem(previous, 400, "invalid_csrf");
        using var second = HttpsClient(app, certificate, copy);
        using var replay = await second.GetAsync("/api/auth/session");
        await CheckProblem(replay, 401, "unauthenticated");
        copy.Add(origin, new Cookie(AuthCookie, auth.Value, "/") { Secure = true, HttpOnly = true });
        ticketClock.Now = ticketClock.Now.AddHours(8);
        using var expired = await second.GetAsync("/api/auth/session");
        await CheckProblem(expired, 401, "unauthenticated");
    }

    [Theory]
    [InlineData("inactive", TestPassword)]
    [InlineData("locked", TestPassword)]
    [InlineData("missing", TestPassword)]
    [InlineData("synthetic", "incorrect")]
    public async Task TlsCredentialsReturnGenericFailures(string name, string password)
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var cookies = new CookieContainer();
        using var client = HttpsClient(app, certificate, cookies);
        using var result = await Submit(client, await RequestToken(client), name: name, password: password);
        await CheckProblem(result, 401, "unauthenticated");
        Assert.Null(cookies.GetCookies(client.BaseAddress!)[AuthCookie]);
    }

    [Fact]
    public async Task TlsTicketSurvivesHostRestartButRejectsTamperingRevocationAndStorageLoss()
    {
        using var certificate = LoopbackCertificate();
        var cookies = new CookieContainer();
        await using (var first = await StartAuthentication(certificate))
        {
            using var client = HttpsClient(first, certificate, cookies);
            using var login = await Submit(client, await RequestToken(client));
            await CheckSession(login);
            await first.StopAsync();
        }
        await using var app = await StartAuthentication(certificate, initialize: false);
        using var restarted = HttpsClient(app, certificate, cookies);
        ticketClock.Now = ticketClock.Now.AddHours(7);
        using var live = await restarted.GetAsync("/api/auth/session");
        await CheckSession(live);
        Assert.False(live.Headers.Contains("Set-Cookie"));
        var original = cookies.GetCookies(restarted.BaseAddress!)[AuthCookie]!.Value;
        var forged = new CookieContainer();
        var altered = original[..40] + (original[40] == 'A' ? 'B' : 'A') + original[41..];
        forged.Add(restarted.BaseAddress!, new Cookie(AuthCookie, altered, "/") { Secure = true });
        using var wrong = HttpsClient(app, certificate, forged);
        using var rejected = await wrong.GetAsync("/api/auth/session");
        await CheckProblem(rejected, 401, "unauthenticated");
        var keys = app.Services.GetRequiredService<IKeyManager>();
        var old = Assert.Single(keys.GetAllKeys());
        var now = DateTimeOffset.UtcNow;
        keys.CreateNewKey(now, now.AddDays(90));
        keys.RevokeKey(old.KeyId);
        using var revoked = await restarted.GetAsync("/api/auth/session");
        await CheckProblem(revoked, 401, "unauthenticated");
        File.Delete(Storage().Marker);
        app.Services.GetRequiredService<KeyRingAvailability>().Refresh();
        foreach (var route in new[] { "antiforgery", "session", "login", "logout" })
        {
            using var result = route is "login" or "logout"
                ? await restarted.PostAsync("/api/auth/" + route, null)
                : await restarted.GetAsync("/api/auth/" + route);
            await CheckProblem(result, 503, "authentication_unavailable");
        }
        Assert.Equal("{\"status\":\"ok\"}", await restarted.GetStringAsync("/api/health"));
        Assert.Equal("{\"status\":\"ready\"}", await restarted.GetStringAsync("/api/ready"));
    }
}
