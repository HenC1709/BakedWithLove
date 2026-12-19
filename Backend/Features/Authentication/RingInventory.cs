using System.Security.Cryptography;
using System.Text.Json;
using System.Xml.Linq;

namespace BakedWithLove.Api.Features.Authentication;

internal static class RingInventory
{
    internal static void Initialize(ProtectionStorage storage, Guid first)
    {
        var entries = KeyRingInspection.ReadSnapshot(storage);
        if (entries.Count != 2 || !entries.ContainsKey($"key-{first:D}.xml"))
            throw new CryptographicException();
        Save(storage, entries, replace: false);
    }

    internal static Dictionary<string, string> Verify(ProtectionStorage storage)
    {
        KeyRingInspection.CheckPath(storage.Reference);
        KeyRingInspection.CheckPath(storage.Keys.FullName);
        if (File.Exists(storage.ExternalBlock) || File.Exists(storage.Block)
            || OperatingSystem.IsLinux() && !ProtectionStorage.Private(storage.TrustPath))
            throw new CryptographicException();
        var expected = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllBytes(storage.Reference));
        var current = KeyRingInspection.ReadSnapshot(storage);
        if (expected is null || expected.Count != current.Count
            || expected.Any(e => !current.TryGetValue(e.Key, out var hash) || hash != e.Value))
            throw new CryptographicException();
        return current;
    }

    internal static void Append(ProtectionStorage storage, string name, XElement element, Action write)
    {
        var expected = Verify(storage);
        var file = name + ".xml";
        if (Path.GetFileName(file) != file || expected.ContainsKey(file))
            throw new CryptographicException();
        write();
        var path = Path.Combine(storage.Keys.FullName, file);
        KeyRingInspection.CheckPath(path);
        var bytes = File.ReadAllBytes(path);
        using var input = new MemoryStream(bytes);
        if (!XNode.DeepEquals(XElement.Load(input), XElement.Parse(element.ToString())))
            throw new CryptographicException();
        expected.Add(file, Convert.ToHexString(SHA256.HashData(bytes)));
        Save(storage, expected, replace: true);
    }

    private static void Save(ProtectionStorage storage, Dictionary<string, string> entries, bool replace)
    {
        KeyRingInspection.CheckPath(storage.TrustPath);
        var temporary = Path.Combine(storage.TrustPath, Path.GetRandomFileName());
        using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            JsonSerializer.Serialize(output, entries);
            output.Flush(flushToDisk: true);
        }
        File.Move(temporary, storage.Reference, overwrite: replace);
    }
}
