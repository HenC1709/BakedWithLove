using System.Net;
using System.Threading.RateLimiting;

namespace BakedWithLove.Api.Features.Authentication;

// Ventanas por origen, sin temporizadores por IP ni una partición ilimitada por cada cabecera.
internal sealed class LoginWindows(TimeProvider clock) : PartitionedRateLimiter<HttpContext>
{
    internal const int Capacity = 4096;
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(60);
    private readonly Dictionary<IPAddress, Bucket> buckets = [];
    private readonly Queue<Bucket> expiration = new();
    private readonly Lock gate = new();
    private sealed record Bucket(IPAddress Address, long Start, FixedWindowRateLimiter Limiter);

    internal static IPAddress Normalize(IPAddress address) =>
        address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : new IPAddress(address.GetAddressBytes());

    protected override RateLimitLease AttemptAcquireCore(HttpContext resource, int permitCount)
    {
        var address = Normalize(resource.Connection.RemoteIpAddress ?? IPAddress.None);
        lock (gate)
        {
            var now = clock.GetTimestamp();
            while (expiration.TryPeek(out var oldest) && clock.GetElapsedTime(oldest.Start, now) >= Window)
            {
                expiration.Dequeue();
                buckets.Remove(oldest.Address);
                oldest.Limiter.Dispose();
            }

            if (!buckets.TryGetValue(address, out var bucket))
            {
                if (buckets.Count >= Capacity)
                    return new Denied(Window - clock.GetElapsedTime(expiration.Peek().Start, now));
                bucket = new Bucket(address, now, new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = Window,
                    QueueLimit = 0,
                    AutoReplenishment = false
                }));
                expiration.Enqueue(bucket);
                buckets.Add(address, bucket);
            }

            var lease = bucket.Limiter.AttemptAcquire(permitCount);
            if (lease.IsAcquired)
                return lease;
            lease.Dispose();
            return new Denied(Window - clock.GetElapsedTime(bucket.Start, now));
        }
    }

    protected override ValueTask<RateLimitLease> AcquireAsyncCore(HttpContext resource, int permitCount,
        CancellationToken cancellationToken) => ValueTask.FromResult(AttemptAcquireCore(resource, permitCount));

    public override RateLimiterStatistics? GetStatistics(HttpContext resource)
    {
        lock (gate)
            return buckets.GetValueOrDefault(Normalize(resource.Connection.RemoteIpAddress ?? IPAddress.None))
                ?.Limiter.GetStatistics();
    }

    protected override void Dispose(bool disposing)
    {
        if (!disposing)
            return;
        lock (gate)
        {
            foreach (var bucket in buckets.Values)
                bucket.Limiter.Dispose();
            buckets.Clear();
            expiration.Clear();
        }
    }

    private sealed class Denied(TimeSpan remaining) : RateLimitLease
    {
        public override bool IsAcquired => false;
        public override IEnumerable<string> MetadataNames => [MetadataName.RetryAfter.Name];
        public override bool TryGetMetadata(string metadataName, out object? metadata)
        {
            metadata = metadataName == MetadataName.RetryAfter.Name ? remaining : null;
            return metadata != null;
        }
    }
}
