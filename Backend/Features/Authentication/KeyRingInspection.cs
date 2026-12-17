using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace BakedWithLove.Api.Features.Authentication;

internal static class KeyRingInspection
{
    internal static (Dictionary<string, string> Files, HashSet<Guid> Allowed) Inspect(ProtectionStorage storage,
        Dictionary<string, string>? previous, bool allowAppend = false)
    {
        var keys = storage.Keys.FullName;
        CheckPath(keys);
        CheckPath(storage.Marker);
        if (File.Exists(storage.Block))
            throw new CryptographicException();

        using var certificate = ReloadCertificate(storage);
        if (certificate != null)
        {
            var refreshed = storage with { Certificate = certificate };
            if (storage.Protector != refreshed.Protector)
                throw new CryptographicException();
            storage = refreshed;
        }

        var snapshot = ReadSnapshot(storage);
        if (previous != null && ((!allowAppend && previous.Count != snapshot.Count)
            || previous.Any(entry => !snapshot.TryGetValue(entry.Key, out var hash) || hash != entry.Value)))
            throw new CryptographicException();

        var count = snapshot.Keys.Count(name => name.StartsWith("key-", StringComparison.Ordinal));
        if (count == 0)
            throw new CryptographicException();
        var allowed = VerifyWithHistory(storage, count);
        var probe = Path.Combine(keys, Path.GetRandomFileName());
        using var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.ReadWrite,
            FileShare.None, 1, FileOptions.DeleteOnClose);
        stream.WriteByte(1);
        stream.Position = 0;
        if (stream.ReadByte() != 1)
            throw new IOException();
        return (snapshot, allowed);
    }

    private static HashSet<Guid> VerifyWithHistory(ProtectionStorage storage, int count)
    {
        if (storage.HistoricalPaths.Length == 0)
        {
            return EditorialDataProtection.VerifyPersistedKeys(storage, count);
        }

        var history = new List<X509Certificate2>();
        try
        {
            foreach (var path in storage.HistoricalPaths)
            {
                CheckPath(path);
                if (!ProtectionStorage.Private(path))
                    throw new UnauthorizedAccessException();
                var old = ProtectionStorage.LoadCertificate(path, historical: true);
                history.Add(old);
                if (!old.Equals(storage.Historical[history.Count - 1]))
                    throw new CryptographicException();
            }
            return EditorialDataProtection.VerifyPersistedKeys(storage with { Historical = history.ToArray() }, count);
        }
        finally
        {
            foreach (var old in history)
                old.Dispose();
        }
    }

    private static X509Certificate2? ReloadCertificate(ProtectionStorage storage)
    {
        if (storage.CertificatePath is not { } pem)
            return null;
        CheckPath(pem);
        if (!ProtectionStorage.Private(pem) || !ProtectionStorage.Private(storage.Keys.FullName)
            || !ProtectionStorage.Private(storage.Keys.Parent!.FullName)
            || !ProtectionStorage.Private(storage.Keys.Parent.Parent!.FullName))
            throw new UnauthorizedAccessException();
        return ProtectionStorage.LoadCertificate(pem);
    }

    internal static void CheckPath(string path)
    {
        for (var item = new DirectoryInfo(path); item != null; item = item.Parent)
            if (File.GetAttributes(item.FullName).HasFlag(FileAttributes.ReparsePoint))
                throw new CryptographicException();
    }

    internal static Dictionary<string, string> ReadSnapshot(ProtectionStorage storage)
    {
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(storage.Keys.FullName, "*.xml").Append(storage.Marker))
        {
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new CryptographicException();
            using var file = File.OpenRead(path);
            hashes.Add(Path.GetFileName(path), Convert.ToHexString(SHA256.HashData(file)));
        }
        return hashes;
    }
}
