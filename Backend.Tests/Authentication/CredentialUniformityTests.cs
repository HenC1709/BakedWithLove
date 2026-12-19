using System.Diagnostics;
using System.Net;
using BakedWithLove.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task RejectedCredentialsMatchAcrossAccountsAndReportTimings()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        using var client = HttpsClient(app, certificate, new CookieContainer());
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        var token = await RequestToken(client);
        string[] names = ["missing", "inactive", "locked", "synthetic"];
        var samples = names.ToDictionary(name => name, _ => new List<double>());
        string? expectedBody = null;
        string[]? expectedHeaders = null;
        const int repetitions = 20;
        for (var round = 0; round <= repetitions; round++)
        {
            // Mantener el cuarto caso desbloqueado en todo el ensayo, incluyendo el calentamiento.
            if (round % 4 == 0)
                await db.Users.Where(u => u.Id == Account).ExecuteUpdateAsync(set => set.SetProperty(u => u.AccessFailedCount, 0));
            for (var i = 0; i < names.Length; i++)
            {
                var name = names[(round + i) % names.Length];
                var start = Stopwatch.GetTimestamp();
                using var result = await Submit(client, token, name: name, password: WrongPassword);
                var elapsed = Stopwatch.GetElapsedTime(start);
                if (round != 0)
                    samples[name].Add(elapsed.TotalMilliseconds);
                await CheckProblem(result, 401, "unauthenticated");
                Assert.False(result.Headers.Contains("Set-Cookie"));
                Assert.False(result.Headers.Contains("Retry-After"));
                var body = await result.Content.ReadAsStringAsync();
                var headers = result.Headers.Concat(result.Content.Headers)
                    .Where(header => !header.Key.Equals("Date", StringComparison.OrdinalIgnoreCase))
                    .Select(header => header.Key + "=" + string.Join(",", header.Value))
                    .Order(StringComparer.Ordinal).ToArray();
                expectedBody ??= body;
                expectedHeaders ??= headers;
                Assert.Equal(expectedBody, body);
                Assert.Equal(expectedHeaders, headers);
            }
            Assert.Equal(round % 4 + 1, (await AccountState(db)).AccessFailedCount);
        }
        foreach (var (name, times) in samples)
        {
            times.Sort();
            output.WriteLine("{0} n={1} p50={2:F2} ms p95={3:F2} ms", name, times.Count, times[9], times[18]);
            Assert.True(times[9] >= 190, "Una ruta de rechazo omitió la espera mínima.");
        }
    }
}
