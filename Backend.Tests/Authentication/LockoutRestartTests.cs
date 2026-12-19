using System.Net;
using BakedWithLove.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task LockoutSurvivesSeparateApiProcessesAndDoesNotLogCredentials()
    {
        var tlsPath = Path.Combine(temp.FullName, "loopback.pfx");
        using var certificate = LoopbackCertificate(tlsPath);
        await using (var setup = await StartAuthentication(certificate))
            await setup.StopAsync();

        var options = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(options, Path.Combine(temp.FullName, "synthetic.db"));
        await using var db = new BakedWithLoveDbContext(options.Options);
        var storage = Storage();
        DateTimeOffset? lockedUntil = null;
        for (var run = 1; run <= 3; run++)
        {
            await RunApi(storage, async (process, token) =>
            {
                const string marker = "Now listening on: ";
                var secrets = new List<string> { TestPassword, WrongPassword, Account, "missing-log-probe" };
                var account = await AccountState(db);
                secrets.Add(account.PasswordHash!);
                secrets.Add(account.SecurityStamp!);
                var lines = new List<string>();
                var errors = process.StandardError.ReadToEndAsync(token);
                Uri? origin = null;
                while (await process.StandardOutput.ReadLineAsync(token) is { } line)
                {
                    lines.Add(line);
                    var index = line.IndexOf(marker, StringComparison.Ordinal);
                    if (index < 0)
                        continue;
                    origin = new Uri(line[(index + marker.Length)..].Trim());
                    break;
                }
                Assert.NotNull(origin);
                var remaining = process.StandardOutput.ReadToEndAsync(token);
                var jar = new CookieContainer();
                using var client = HttpsClient(origin, certificate, jar);
                client.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.243");
                secrets.Add("192.0.2.243");
                var csrf = await RequestToken(client);
                secrets.Add(csrf);
                secrets.Add(jar.GetCookies(origin)[CsrfCookie]!.Value);
                if (run == 1)
                {
                    using var unknown = await Submit(client, csrf, name: "missing-log-probe");
                    await CheckProblem(unknown, 401, "unauthenticated");
                    using var login = await Submit(client, csrf);
                    await CheckSession(login);
                    secrets.Add(jar.GetCookies(origin)[AuthCookie]!.Value);
                    csrf = await RequestToken(client);
                    secrets.Add(csrf);
                    for (var i = 0; i < 4; i++)
                        await Denied(client, csrf);
                    for (var i = 0; i < 4; i++)
                    {
                        using var invalid = await Submit(client, null);
                        await CheckProblem(invalid, 400, "invalid_csrf");
                    }
                    using var limited = await Submit(client, csrf);
                    await CheckProblem(limited, 429, "rate_limited");
                    Assert.NotNull(limited.Headers.RetryAfter);
                    Assert.False(limited.Headers.Contains("Set-Cookie"));
                    Assert.Equal(4, (await AccountState(db)).AccessFailedCount);
                }
                else if (run == 2)
                {
                    Assert.Equal(4, (await AccountState(db)).AccessFailedCount);
                    await Denied(client, csrf);
                    lockedUntil = (await AccountState(db)).LockoutEnd;
                    Assert.True(lockedUntil > DateTimeOffset.UtcNow);
                }
                else
                {
                    await Denied(client, csrf, TestPassword);
                    Assert.Equal(lockedUntil, (await AccountState(db)).LockoutEnd);
                }
                Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health", token));
                process.Kill();
                await process.WaitForExitAsync(token);
                lines.Add(await remaining);
                lines.Add(await errors);
                var logs = string.Join('\n', lines);
                var leaked = secrets.Any(value => logs.Contains(value, StringComparison.OrdinalIgnoreCase));
                Assert.False(leaked, "Datos sensibles detectados en la salida del proceso.");
            }, tlsPath);
        }
    }
}
