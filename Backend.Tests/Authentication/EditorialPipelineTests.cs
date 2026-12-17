using System.Net;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Theory]
    [InlineData(null, 8)]
    [InlineData("2", 2)]
    public async Task EditorialPipelineEnforcesAbsoluteExpiryAndSessionCookies(string? hours, int duration)
    {
        await using var app = await StartEditorialPipeline(hours: hours);
        using var client = Client(app);
        var cookie = await Issue(client);
        var options = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        var ticket = options.TicketDataFormat.Unprotect(cookie.Split('=', 2)[1])!;
        Assert.False(ticket.Properties.IsPersistent);
        Assert.False(ticket.Properties.AllowRefresh);
        Assert.Equal(ticketClock.Now.AddHours(duration), ticket.Properties.ExpiresUtc);
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.Equal("public", await client.GetStringAsync("/probe"));
        ticketClock.Now = ticketClock.Now.AddHours(duration).AddSeconds(-1);
        using var valid = await client.GetAsync("/api/admin/test-identity");
        Assert.Equal(HttpStatusCode.NoContent, valid.StatusCode);
        Assert.True(valid.Headers.CacheControl?.NoStore);
        Assert.False(valid.Headers.Contains("Set-Cookie"));
        ticketClock.Now = ticketClock.Now.AddSeconds(1);
        using var expired = await client.GetAsync("/api/admin/test-identity");
        await CheckProblem(expired, 401, "unauthenticated");
    }

    [Fact]
    public async Task EditorialPipelineNeverRedirectsChallengesOrForbiddenRequests()
    {
        await using var app = await StartEditorialPipeline();
        using var client = Client(app);
        client.DefaultRequestHeaders.Add("Accept", "text/html");
        using var anonymous = await client.GetAsync("/api/admin/test-identity");
        await CheckProblem(anonymous, 401, "unauthenticated");
        var cookie = await Issue(client);
        client.DefaultRequestHeaders.Add("Cookie", cookie);
        using var forbidden = await client.GetAsync("/api/admin/test-permission");
        await CheckProblem(forbidden, 403, "forbidden");
        client.DefaultRequestHeaders.Remove("Cookie");
        client.DefaultRequestHeaders.Add("Cookie", "__Host-BWL.Auth=invalid");
        using var invalid = await client.GetAsync("/api/admin/test-identity");
        await CheckProblem(invalid, 401, "unauthenticated");
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("wrong")]
    [InlineData("duplicate")]
    [InlineData("form")]
    [InlineData("no-cookie")]
    [InlineData("changed-identity")]
    public async Task EditorialPipelineRequiresMatchingCookieHeaderAndIdentity(string failure)
    {
        await using var app = await StartEditorialPipeline();
        using var client = Client(app);
        var (cookie, token) = await Token(client);
        if (failure == "changed-identity")
            cookie += "; " + await Issue(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/test-write");
        if (failure != "no-cookie")
            request.Headers.Add("Cookie", cookie);
        if (failure == "form")
            request.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token });
        if (failure is not ("missing" or "form"))
            request.Headers.Add("X-CSRF-TOKEN", failure == "wrong" ? "tampered" : token);
        if (failure == "duplicate")
            request.Headers.Add("X-CSRF-TOKEN", token);
        using var result = await client.SendAsync(request);
        await CheckProblem(result, 400, "invalid_csrf");
        Assert.False(result.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task EditorialPipelineAllowsFreshTokenForAuthenticatedIdentity()
    {
        await using var app = await StartEditorialPipeline();
        using var client = Client(app);
        var auth = await Issue(client);
        client.DefaultRequestHeaders.Add("Cookie", auth);
        var (csrf, token) = await Token(client);
        client.DefaultRequestHeaders.Remove("Cookie");
        client.DefaultRequestHeaders.Add("Cookie", $"{auth}; {csrf}");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token);
        using var result = await client.PostAsync("/api/auth/test-write", null);
        Assert.Equal(HttpStatusCode.NoContent, result.StatusCode);
        Assert.True(result.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("/api/auth/test-token")]
    [InlineData("/api/admin/test-identity")]
    public async Task EditorialPipelineRejectsDevelopmentHttpBeforeCookies(string path)
    {
        await using var app = await StartEditorialPipeline(https: false);
        using var client = Client(app);
        using var response = await client.GetAsync(path);
        await CheckProblem(response, 400, "invalid_request");
        Assert.False(response.Headers.Contains("Set-Cookie"));
        Assert.Equal(0, cookieReads);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("invalid")]
    public async Task EditorialPipelineConfigurationFailureLeavesPublicHealthAvailable(string? hours)
    {
        await using var app = await StartEditorialPipeline(configured: hours != null, hours: hours);
        using var client = Client(app);
        client.DefaultRequestHeaders.Add("Cookie", "__Host-BWL.Auth=invalid");
        using var result = await client.PostAsync("/api/auth/test-write", null);
        await CheckProblem(result, 503, "authentication_unavailable");
        Assert.Equal(0, cookieReads);
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
        using var ready = await client.GetAsync("/api/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal("{\"status\":\"unavailable\"}", await ready.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task EditorialPipelineBlocksEvenValidTicketBeforeCookieHandlerOrCsrf()
    {
        await using var app = await StartEditorialPipeline();
        using var client = Client(app);
        client.DefaultRequestHeaders.Add("Cookie", await Issue(client));
        using var healthy = await client.GetAsync("/api/admin/test-identity");
        Assert.Equal(HttpStatusCode.NoContent, healthy.StatusCode);
        var reads = cookieReads;
        Assert.True(reads > 0);
        var monitor = app.Services.GetRequiredService<KeyRingAvailability>();
        File.Delete(Path.Combine(root, "Testing", "initial-key"));
        monitor.Refresh();
        Assert.Equal(PrivateProtectionState.Blocked, monitor.State);
        using var blocked = await client.GetAsync("/api/admin/test-identity");
        using var write = await client.PostAsync("/api/auth/test-write", null);
        await CheckProblem(blocked, 503, "authentication_unavailable");
        await CheckProblem(write, 503, "authentication_unavailable");
        Assert.Equal(reads, cookieReads);
        Assert.False(blocked.Headers.Contains("Set-Cookie"));
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
    }
}
