using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private const string Account = "synthetic-id";
    private const string SessionPath = "/api/auth/session";
    private const string NewPassword = "Synthetic!8-Changed";

    private static async Task LoginAsEditor(HttpClient client, string password = TestPassword)
    {
        using var response = await Submit(client, await RequestToken(client), password: password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task RejectedSession(HttpClient client, CookieContainer cookies)
    {
        using var result = await client.GetAsync(SessionPath);
        await CheckProblem(result, 401, "unauthenticated");
        Assert.Null(cookies.GetCookies(client.BaseAddress!)[AuthCookie]);
    }

    [Theory]
    [InlineData("inactive-only")]
    [InlineData("deactivate")]
    [InlineData("password")]
    [InlineData("grant")]
    [InlineData("remove")]
    [InlineData("stamp")]
    [InlineData("deleted")]
    [InlineData("claims-only")]
    public async Task CurrentAuthorizationRejectsBothDevicesAfterSecurityChange(string operation)
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var computer = new CookieContainer();
        var phone = new CookieContainer();
        using var first = HttpsClient(app, certificate, computer);
        using var second = HttpsClient(app, certificate, phone);
        await LoginAsEditor(first);
        await LoginAsEditor(second);
        var changes = app.Services.GetRequiredService<EditorialSecurityChanges>();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var before = await db.Users.SingleAsync(u => u.Id == Account);
        switch (operation)
        {
            case "inactive-only":
                await db.Users.Where(u => u.Id == Account).ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
                break;
            case "deactivate":
                Assert.True((await changes.SetActiveAsync(Account, false, default)).Succeeded);
                Assert.True((await changes.SetActiveAsync(Account, true, default)).Succeeded);
                break;
            case "password":
                Assert.True((await changes.ChangePasswordAsync(Account, TestPassword, NewPassword, default)).Succeeded);
                break;
            case "grant":
                Assert.True((await changes.SetPermissionAsync(Account, "publish", true, default)).Succeeded);
                break;
            case "remove":
                Assert.True((await changes.SetPermissionAsync(Account, "edit", false, default)).Succeeded);
                break;
            case "stamp":
                var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                Assert.True((await users.UpdateSecurityStampAsync(before)).Succeeded);
                break;
            case "deleted":
                await db.Users.Where(u => u.Id == Account).ExecuteDeleteAsync();
                break;
            case "claims-only":
                await db.UserClaims.Where(c => c.UserId == Account).ExecuteDeleteAsync();
                break;
        }
        if (operation is "grant" or "remove" or "deactivate" or "password")
            Assert.NotEqual(before.SecurityStamp,
                await db.Users.Where(u => u.Id == Account).Select(u => u.SecurityStamp).SingleAsync());
        await RejectedSession(first, computer);
        await RejectedSession(second, phone);
        if (operation == "password")
        {
            using var old = await Submit(first, await RequestToken(first));
            await CheckProblem(old, 401, "unauthenticated");
            await LoginAsEditor(second, NewPassword);
        }
        Assert.Equal("{\"status\":\"ok\"}", await first.GetStringAsync("/api/health"));
    }

    [Fact]
    public async Task CurrentAuthorizationEnforcesEveryPermissionCombinationAndInvalidatesPreviousTicket()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var changes = app.Services.GetRequiredService<EditorialSecurityChanges>();
        var cookies = new CookieContainer();
        using var client = HttpsClient(app, certificate, cookies);
        string[] permissions = ["edit", "publish", "availability"];
        var previous = 1;
        await LoginAsEditor(client);
        foreach (var mask in new[] { 0, 2, 3, 7, 6, 4, 5, 1 })
        {
            var index = Array.IndexOf(new[] { 1, 2, 4 }, previous ^ mask);
            var granted = (mask & (1 << index)) != 0;
            Assert.True((await changes.SetPermissionAsync(Account, permissions[index], granted, default)).Succeeded);
            await RejectedSession(client, cookies);
            await LoginAsEditor(client);
            using var response = await client.GetAsync(SessionPath);
            Assert.False(response.Headers.Contains("Set-Cookie"));
            var session = await response.Content.ReadFromJsonAsync<JsonElement>();
            var expected = permissions.Where((_, i) => (mask & (1 << i)) != 0).Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(expected, session.GetProperty("permissions").Deserialize<string[]>());
            foreach (var permission in permissions)
            {
                using var probe = await client.GetAsync("/api/admin/probe/" + permission);
                if (expected.Contains(permission))
                    Assert.Equal(HttpStatusCode.NoContent, probe.StatusCode);
                else
                    await CheckProblem(probe, 403, "forbidden");
            }
            previous = mask;
        }
    }

    [Fact]
    public async Task CurrentAuthorizationPreservesTicketOnSqliteFailureWithoutRenewal()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var cookies = new CookieContainer();
        using var client = HttpsClient(app, certificate, cookies);
        await LoginAsEditor(client);
        var original = cookies.GetCookies(client.BaseAddress!)[AuthCookie]!.Value;
        ticketClock.Now = ticketClock.Now.AddHours(7);
        var file = Path.Combine(temp.FullName, "synthetic.db");
        using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            using var failed = await client.GetAsync(SessionPath);
            await CheckProblem(failed, 503, "authentication_unavailable");
            Assert.False(failed.Headers.Contains("Set-Cookie"));
            var cookiePreserved = original == cookies.GetCookies(client.BaseAddress!)[AuthCookie]!.Value;
            Assert.True(cookiePreserved);
            Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
        }
        using var recovered = await client.GetAsync(SessionPath);
        await CheckSession(recovered);
        Assert.False(recovered.Headers.Contains("Set-Cookie"));
        ticketClock.Now = ticketClock.Now.AddHours(1);
        using var expired = await client.GetAsync(SessionPath);
        await CheckProblem(expired, 401, "unauthenticated");
    }
}
