using System.Security.Cryptography;

namespace BakedWithLove.Api.Features.Authentication;

internal enum PrivateProtectionState { Unknown, Available, Unavailable, Blocked }

internal sealed class KeyRingAvailability(ProtectionStorage? storage, TimeProvider clock,
    ILogger<KeyRingAvailability> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);
    private readonly object sync = new();
    private Dictionary<string, string>? snapshot;
    private volatile HashSet<Guid> allowed = [];
    private sealed record Result(PrivateProtectionState State, long Timestamp);
    private volatile Result last = new(PrivateProtectionState.Unknown, 0);

    internal PrivateProtectionState State
    {
        get
        {
            var result = last;
            return result.State == PrivateProtectionState.Available
                && clock.GetElapsedTime(result.Timestamp) >= Interval * 2
                ? PrivateProtectionState.Unavailable : result.State;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            Refresh();
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal void RequireAvailable()
    {
        if (last.State == PrivateProtectionState.Unknown && ExecuteTask is null)
            Refresh();
        if (State != PrivateProtectionState.Available)
            throw new CryptographicException("Protección privada no disponible.");
    }

    internal void Refresh()
    {
        lock (sync)
            Inspect();
    }

    internal void RequireAllowed(ReadOnlySpan<byte> payload)
    {
        RequireAvailable();
        if (payload.Length < 20 || !payload[..4].SequenceEqual((ReadOnlySpan<byte>)[0x09, 0xf0, 0xc9, 0xf0])
            || !allowed.Contains(new Guid(payload.Slice(4, 16))))
            throw new CryptographicException("Clave no disponible.");
    }

    internal void Write(Action write)
    {
        lock (sync)
        {
            Inspect();
            RequireAvailable();
            try
            {
                write();
            }
            catch
            {
                Report(PrivateProtectionState.Unavailable);
                throw new CryptographicException("No se pudo guardar la clave.");
            }
            Inspect(allowAppend: true);
            RequireAvailable();
        }
    }

    private void Inspect(bool allowAppend = false)
    {
        if (last.State == PrivateProtectionState.Blocked)
            return;
        if (storage is null)
        {
            Report(PrivateProtectionState.Unavailable);
            return;
        }
        var started = clock.GetTimestamp();
        try
        {
            (snapshot, allowed) = KeyRingInspection.Inspect(storage, snapshot, allowAppend);
            Report(clock.GetElapsedTime(started) < Interval * 2
                ? PrivateProtectionState.Available : PrivateProtectionState.Unavailable, started);
        }
        catch (IOException error) when (error is not (FileNotFoundException or DirectoryNotFoundException))
        {
            Report(PrivateProtectionState.Unavailable);
        }
        catch (UnauthorizedAccessException)
        {
            Report(PrivateProtectionState.Unavailable);
        }
        catch (Exception)
        {
            Report(PrivateProtectionState.Blocked);
            PersistBlock(storage);
        }
    }

    private void PersistBlock(ProtectionStorage target)
    {
        try
        {
            if (snapshot is null && !File.Exists(target.Reference) && !File.Exists(target.Marker)
                && (!Directory.Exists(target.Keys.FullName) || !target.Keys.EnumerateFileSystemInfos().Any()))
                return;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        var external = TryBlock(target.ExternalBlock);
        var local = TryBlock(target.Block);
        if (!external && !local)
            logger.LogError("Bloqueo criptográfico limitado al proceso. Revisar el almacenamiento.");
        else if (!external || !local)
            logger.LogError("Bloqueo criptográfico persistido en una sola ubicación. Revisar el almacenamiento.");
    }

    private static bool TryBlock(string path)
    {
        try
        {
            KeyRingInspection.CheckPath(Path.GetDirectoryName(path)!);
            if (!File.Exists(path))
            {
                using var marker = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                marker.Flush(flushToDisk: true);
            }
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void Report(PrivateProtectionState state, long timestamp = 0)
    {
        var changed = last.State != state;
        last = new(state, timestamp);
        if (!changed)
            return;
        if (state == PrivateProtectionState.Available)
            logger.LogInformation("Protección privada disponible.");
        else
            logger.LogError("Protección privada denegada. Estado {State}.", state);
    }
}
