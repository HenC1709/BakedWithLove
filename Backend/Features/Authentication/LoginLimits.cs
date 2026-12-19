using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;

namespace BakedWithLove.Api.Features.Authentication;

internal sealed class LoginEndpoint;

internal static class LoginLimits
{
    internal static void AddLoginLimits(this IServiceCollection services, IConfiguration configuration)
    {
        if (configuration.GetValue<bool>("ForwardedHeaders_Enabled")
            || configuration.GetValue<bool>("ASPNETCORE_FORWARDEDHEADERS_ENABLED"))
            throw new InvalidOperationException("No se admite el reenvío automático de cabeceras.");
        var proxies = configuration.GetSection("Authentication:TrustedProxies").GetChildren()
            .Select(entry => IPAddress.TryParse(entry.Value, out var ip)
                ? LoginWindows.Normalize(ip)
                : throw new InvalidOperationException("Dirección de proxy de autenticación inválida.")).ToArray();
        services.AddSingleton(new TrustedLoginProxies(proxies));
        services.AddLogging(logging => logging.AddFilter("Microsoft.AspNetCore.HttpOverrides", LogLevel.Warning));
        services.AddSingleton(_ => new LoginWindows(TimeProvider.System));
        services.AddSingleton(_ => new ConcurrencyLimiter(new ConcurrencyLimiterOptions
        {
            PermitLimit = 2,
            QueueLimit = 0
        }));
        services.AddRateLimiter();
        services.AddOptions<RateLimiterOptions>().Configure<LoginWindows>((options, windows) =>
        {
            options.GlobalLimiter = windows;
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (rejection, _) =>
            {
                var wait = rejection.Lease.TryGetMetadata(MetadataName.RetryAfter, out var remaining)
                    ? remaining : TimeSpan.FromSeconds(1);
                return new ValueTask(Reject(rejection.HttpContext, wait));
            };
        });
    }

    private sealed record TrustedLoginProxies(IPAddress[] Addresses);

    internal static void UseLoginLimits(this WebApplication app)
    {
        var concurrency = app.Services.GetRequiredService<ConcurrencyLimiter>();
        app.UseWhen(context => context.GetEndpoint()?.Metadata.GetMetadata<LoginEndpoint>() != null, branch =>
        {
            var proxies = app.Services.GetRequiredService<TrustedLoginProxies>().Addresses;
            if (proxies.Length > 0)
            {
                var options = new ForwardedHeadersOptions
                {
                    ForwardedHeaders = ForwardedHeaders.XForwardedFor,
                    ForwardLimit = 1
                };
                options.KnownIPNetworks.Clear();
                options.KnownProxies.Clear();
                foreach (var proxy in proxies)
                    options.KnownProxies.Add(proxy);
                branch.UseForwardedHeaders(options);
            }
            branch.UseRateLimiter();
            branch.Use(async (context, next) =>
            {
                using var lease = concurrency.AttemptAcquire();
                if (!lease.IsAcquired)
                {
                    await Reject(context, TimeSpan.FromSeconds(1));
                    return;
                }
                context.Features.Set(lease);
                await next(context);
            });
        });
    }

    // Liberar antes de la espera de F1. El using del middleware cubre errores y cancelaciones.
    internal static void EndVerification(HttpContext context) =>
        context.Features.Get<RateLimitLease>()?.Dispose();

    private static Task Reject(HttpContext context, TimeSpan wait)
    {
        context.Response.Headers.RetryAfter = Math.Max(1, Math.Ceiling(wait.TotalSeconds))
            .ToString(CultureInfo.InvariantCulture);
        return EditorialAccess.Problem(context, 429, "rate_limited");
    }
}
