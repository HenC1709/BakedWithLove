using System.Net;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private sealed class WindowClock : TimeProvider
    {
        public override long TimestampFrequency => 1000;
        public long Milliseconds { get; set; }
        public override long GetTimestamp() => Milliseconds;
    }

    private static async Task Limited(HttpResponseMessage response, int seconds)
    {
        await CheckProblem(response, 429, "rate_limited");
        Assert.Equal(TimeSpan.FromSeconds(seconds), response.Headers.RetryAfter?.Delta);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    private static async Task LoginProbe(HttpClient client, string forwarded, int? wait = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login");
        request.Headers.Add("X-Forwarded-For", forwarded);
        request.Headers.Add("Forwarded", "for=192.0.2.99");
        request.Headers.Add("X-Real-IP", "192.0.2.98");
        using var response = await client.SendAsync(request);
        if (wait.HasValue)
            await Limited(response, wait.Value);
        else
            await CheckProblem(response, 400, "invalid_csrf");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("192.0.2.9")]
    public async Task LoginWindowsIgnoreUntrustedHeadersAndRoundRemainingSecondsUp(string? trusted)
    {
        using var certificate = LoopbackCertificate();
        var clock = new WindowClock();
        await using var app = await StartAuthentication(certificate, trustedProxy: trusted, windowClock: clock);
        using var client = HttpsClient(app, certificate, new CookieContainer());
        var token = await RequestToken(client);
        for (var i = 1; i <= 9; i++)
            await LoginProbe(client, $"192.0.2.{i}");
        using var tenth = await Submit(client, token);
        await CheckSession(tenth);
        using var eleventh = await Submit(client, null);
        await Limited(eleventh, 60);
        clock.Milliseconds = 12501;
        await LoginProbe(client, "203.0.113.3", 48);
        clock.Milliseconds = 59999;
        await LoginProbe(client, "2001:db8::1", 1);
        using var live = await client.GetAsync(SessionPath);
        await CheckSession(live);
        using var logout = await Submit(client, await RequestToken(client), logout: true);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        clock.Milliseconds = 60000;
        for (var i = 0; i < 10; i++)
            await LoginProbe(client, "192.0.2.99");
        await LoginProbe(client, "192.0.2.88", 60);
        File.Delete(Storage().Marker);
        app.Services.GetRequiredService<KeyRingAvailability>().Refresh();
        using var unavailable = await Submit(client, null);
        await CheckProblem(unavailable, 503, "authentication_unavailable");
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
    }

    [Fact]
    public async Task LoginWindowsCheckTransportBeforeAdmissionEvenWithForwardedProto()
    {
        await using var app = await StartEditorialPipeline(https: false);
        using var client = Client(app);
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");
        for (var i = 0; i < 11; i++)
        {
            using var response = await Submit(client, null);
            await CheckProblem(response, 400, "invalid_request");
        }
        Assert.Equal(0, cookieReads);
    }

    [Fact]
    public async Task LoginWindowsTrustOneHopAndNormalizeIndependentIpAddresses()
    {
        using var certificate = LoopbackCertificate();
        var clock = new WindowClock();
        await using var app = await StartAuthentication(certificate, trustedProxy: "127.0.0.1", windowClock: clock);
        using var client = HttpsClient(app, certificate, new CookieContainer());
        for (var i = 0; i < 10; i++)
            await LoginProbe(client, $"203.0.113.{i}, 192.0.2.3");
        await LoginProbe(client, "::ffff:192.0.2.3", 60);
        clock.Milliseconds = 20000;
        for (var i = 0; i < 10; i++)
            await LoginProbe(client, "2001:db8::1");
        await LoginProbe(client, "2001:0db8:0:0:0:0:0:1", 60);
        await LoginProbe(client, "192.0.2.3", 40);
        clock.Milliseconds = 60000;
        await LoginProbe(client, "192.0.2.3");
        await LoginProbe(client, "2001:db8::1", 20);
        await LoginProbe(client, "2001:db8::2");
    }

    [Fact]
    public void LoginWindowsBoundPartitionGrowthWithoutEvictingActiveQuotas()
    {
        var clock = new WindowClock();
        using var windows = new LoginWindows(clock);
        var context = new DefaultHttpContext();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < LoginWindows.Capacity; i++)
        {
            context.Connection.RemoteIpAddress = new IPAddress(new byte[] { 10, 0, (byte)(i >> 8), (byte)i });
            using var accepted = windows.AttemptAcquire(context);
            Assert.True(accepted.IsAcquired);
        }
        output.WriteLine("Asignaciones de prueba, incluidas IP y aserciones: {0} bytes",
            GC.GetAllocatedBytesForCurrentThread() - before);
        var last = context.Connection.RemoteIpAddress;
        context.Connection.RemoteIpAddress = IPAddress.IPv6Loopback;
        using var overflow = windows.AttemptAcquire(context);
        Assert.False(overflow.IsAcquired);
        context.Connection.RemoteIpAddress = last;
        Assert.Equal(9, windows.GetStatistics(context)!.CurrentAvailablePermits);
        clock.Milliseconds = 60000;
        context.Connection.RemoteIpAddress = IPAddress.IPv6Loopback;
        using var admitted = windows.AttemptAcquire(context);
        Assert.True(admitted.IsAcquired);
        context.Connection.RemoteIpAddress = last;
        Assert.Null(windows.GetStatistics(context));
    }
}
