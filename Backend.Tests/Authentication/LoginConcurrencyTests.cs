using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private sealed class VerificationGate : DbCommandInterceptor
    {
        public bool Enabled { get; set; }
        public int Queries;
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (!Enabled || !command.CommandText.Contains("NormalizedUserName", StringComparison.Ordinal))
                return result;
            if (Interlocked.Increment(ref Queries) == 2)
                Entered.TrySetResult();
            var aborted = new HttpContextAccessor().HttpContext!.RequestAborted;
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(10), aborted);
            throw new IOException("Fallo controlado de lectura.");
        }
    }

    [Fact]
    public async Task LoginConcurrencyRejectsDistributedExcessAndReleasesOnDisconnectAndError()
    {
        using var certificate = LoopbackCertificate();
        var gate = new VerificationGate();
        await using var app = await StartAuthentication(certificate, interceptor: gate, trustedProxy: "127.0.0.1");
        var limiter = app.Services.GetRequiredService<ConcurrencyLimiter>();
        RateLimiterStatistics Stats() => Assert.IsType<RateLimiterStatistics>(limiter.GetStatistics());
        using var live = HttpsClient(app, certificate, new CookieContainer());
        await LoginAsEditor(live);
        var logoutToken = await RequestToken(live);
        using var client = HttpsClient(app, certificate, new CookieContainer());
        var csrf = await RequestToken(client);
        async Task<HttpResponseMessage> Send(int host, CancellationToken cancellation = default)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login");
            request.Headers.Add("X-Forwarded-For", $"192.0.2.{host}");
            request.Headers.Add("X-CSRF-TOKEN", csrf);
            request.Content = JsonContent.Create(new { userName = "synthetic", password = WrongPassword });
            return await client.SendAsync(request, cancellation);
        }

        gate.Enabled = true;
        using var cancel = new CancellationTokenSource();
        var first = Send(1, cancel.Token);
        var second = Send(2);
        await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, Stats().CurrentAvailablePermits);
        await Task.WhenAll(Enumerable.Range(3, 12).Select(async ip =>
        {
            using var rejected = await Send(ip);
            await Limited(rejected, 1);
        }));
        Assert.Equal(2, gate.Queries);
        Assert.Equal(0, Stats().CurrentQueuedCount);
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
        Assert.Equal("{\"status\":\"ready\"}", await client.GetStringAsync("/api/ready"));
        using var session = await live.GetAsync(SessionPath);
        await CheckSession(session);
        using var logout = await Submit(live, logoutToken, logout: true);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        gate.Release.TrySetResult();
        using var failed = await second;
        await CheckProblem(failed, 503, "authentication_unavailable");
        Assert.False(failed.Headers.Contains("Set-Cookie"));
        gate.Enabled = false;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (Stats().CurrentAvailablePermits != 2)
            await Task.Delay(10, deadline.Token);
        using var recovered = await Submit(client, csrf);
        await CheckSession(recovered);
    }
}
