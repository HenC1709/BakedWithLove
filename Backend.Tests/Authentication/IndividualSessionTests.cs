using System.Net;
using System.Security.Claims;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static void CopyCookie(Uri origin, CookieContainer source, CookieContainer destination, string name)
    {
        var value = source.GetCookies(origin)[name]!.Value;
        destination.Add(origin, new Cookie(name, value, "/") { Secure = true, HttpOnly = true });
    }

    [Fact]
    public async Task IndividualLogoutIsolatesThreeSessionsAndPersistsAfterRestart()
    {
        using var certificate = LoopbackCertificate();
        var computer = new CookieContainer();
        var phone = new CookieContainer();
        var other = new CookieContainer();
        var copy = new CookieContainer();
        await using (var app = await StartAuthentication(certificate))
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(new ApplicationUser
            {
                Id = "second-id",
                UserName = "second",
                IsActive = true
            }, TestPassword)).Succeeded);
            using var first = HttpsClient(app, certificate, computer);
            using var second = HttpsClient(app, certificate, phone);
            using var third = HttpsClient(app, certificate, other);
            ticketClock.Now = ticketClock.Now.AddMilliseconds(777);
            await LoginAsEditor(first);
            await LoginAsEditor(second);
            using var login = await Submit(third, await RequestToken(third), name: "second");
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var sessions = await db.Set<AdministrativeSession>().AsNoTracking().ToListAsync();
            Assert.Equal(3, sessions.Count);
            foreach (var jar in new[] { computer, phone, other })
            {
                var ticket = ReadTicket(app, jar);
                var row = Assert.Single(sessions, s => s.Id == EditorialSessions.Id(ticket.Principal));
                Assert.Equal(ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier), row.UserId);
                Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(row.CreatedAtUtc), ticket.Properties.IssuedUtc);
                Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(row.ExpiresAtUtc), ticket.Properties.ExpiresUtc);
                Assert.Equal(28800, row.ExpiresAtUtc - row.CreatedAtUtc);
                Assert.Equal(ticketClock.Now.ToUnixTimeSeconds(), row.CreatedAtUtc);
            }
            var origin = first.BaseAddress!;
            CopyCookie(origin, computer, copy, AuthCookie);
            var token = await RequestToken(first);
            // Transferir también la cookie CSRF para aislar la comprobación del identificador.
            CopyCookie(origin, computer, phone, CsrfCookie);
            using var crossed = await Submit(second, token, logout: true);
            await CheckProblem(crossed, 400, "invalid_csrf");
            Assert.False(await db.Set<AdministrativeSession>().AnyAsync(s => s.RevokedAtUtc != null));
            using var logout = await Submit(first, token, logout: true);
            Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
            var revoked = await db.Set<AdministrativeSession>().SingleAsync(s => s.RevokedAtUtc != null);
            Assert.True(revoked.Id == EditorialSessions.Id(ReadTicket(app, copy).Principal));
            using var stillActive = await second.GetAsync(SessionPath);
            await CheckSession(stillActive);
            using var otherActive = await third.GetAsync(SessionPath);
            Assert.Equal(HttpStatusCode.OK, otherActive.StatusCode);
            await app.StopAsync();
        }

        await using var restarted = await StartAuthentication(certificate, initialize: false);
        using var replay = HttpsClient(restarted, certificate, copy);
        await RejectedSession(replay, copy);
        using var live = HttpsClient(restarted, certificate, phone);
        using var verified = await live.GetAsync(SessionPath);
        await CheckSession(verified);
        var changes = restarted.Services.GetRequiredService<EditorialSecurityChanges>();
        Assert.True((await changes.SetPermissionAsync(Account, "publish", true, default)).Succeeded);
        await RejectedSession(live, phone);
        using var independent = HttpsClient(restarted, certificate, other);
        using var unaffected = await independent.GetAsync(SessionPath);
        Assert.Equal(HttpStatusCode.OK, unaffected.StatusCode);
    }

    [Theory]
    [InlineData("legacy")]
    [InlineData("duplicate")]
    [InlineData("owner")]
    [InlineData("missing")]
    [InlineData("expiry")]
    [InlineData("future")]
    public async Task IndividualSessionRejectsUnboundTickets(string change)
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var jar = new CookieContainer();
        using var client = HttpsClient(app, certificate, jar);
        await LoginAsEditor(client);
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var rows = db.Set<AdministrativeSession>();
        switch (change)
        {
            case "future":
                await rows.ExecuteUpdateAsync(set => set.SetProperty(s => s.CreatedAtUtc, s => s.CreatedAtUtc + 1));
                break;
            case "owner":
                await rows.ExecuteUpdateAsync(set => set.SetProperty(s => s.UserId, "inactive-id"));
                break;
            case "missing":
                await rows.ExecuteDeleteAsync();
                break;
            case "expiry":
                await rows.ExecuteUpdateAsync(set => set.SetProperty(s => s.ExpiresAtUtc, s => s.ExpiresAtUtc + 1));
                break;
            default:
                var ticket = ReadTicket(app, jar);
                var identity = (ClaimsIdentity)ticket.Principal.Identity!;
                var claim = identity.FindFirst(EditorialSessions.SessionClaim)!;
                if (change == "legacy")
                    identity.RemoveClaim(claim);
                else
                    identity.AddClaim(claim.Clone());
                var modified = TicketOptions(app).TicketDataFormat.Protect(ticket);
                jar.Add(client.BaseAddress!, new Cookie(AuthCookie, modified, "/") { Secure = true, HttpOnly = true });
                break;
        }
        await RejectedSession(client, jar);
    }
}
