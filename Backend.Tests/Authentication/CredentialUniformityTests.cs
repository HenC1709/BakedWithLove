using System.Diagnostics;
using System.Net;
using BakedWithLove.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task RejectedCredentialsMatchAcrossAccountsAndReportTimings(int parallelism)
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate, trustedProxy: "127.0.0.1");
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
            client.DefaultRequestHeaders.Remove("X-Forwarded-For");
            client.DefaultRequestHeaders.Add("X-Forwarded-For", $"192.0.2.{round + 1}");
            async Task<(string Name, HttpResponseMessage Response, TimeSpan Elapsed)> Measure(int i)
            {
                var name = names[(round + i) % names.Length];
                var start = Stopwatch.GetTimestamp();
                var response = await Submit(client, token, name: name, password: WrongPassword);
                return (name, response, Stopwatch.GetElapsedTime(start));
            }
            foreach (var batch in Enumerable.Range(0, names.Length).Chunk(parallelism))
            {
                foreach (var (name, response, elapsed) in await Task.WhenAll(batch.Select(Measure)))
                {
                    using var result = response;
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
