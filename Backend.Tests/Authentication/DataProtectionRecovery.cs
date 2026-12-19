using System.Security.Cryptography;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private static Guid Rotate(ServiceProvider services)
    {
        var now = DateTimeOffset.UtcNow;
        return services.GetRequiredService<IKeyManager>().CreateNewKey(now, now.AddDays(90)).KeyId;
    }

    private ProtectionStorage CopyRing(ProtectionStorage source, string name)
    {
        var folder = temp.CreateSubdirectory(name);
        var keys = folder.CreateSubdirectory("Keys");
        if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(folder.FullName, File.GetUnixFileMode(source.Keys.Parent!.FullName));
            File.SetUnixFileMode(keys.FullName, File.GetUnixFileMode(source.Keys.FullName));
        }
        var copy = source with { Keys = keys };
        File.Copy(source.Marker, copy.Marker);
        foreach (var xml in source.Keys.GetFiles("*.xml"))
            xml.CopyTo(Path.Combine(keys.FullName, xml.Name));
        return copy;
    }

    [Fact]
    public void IndependentCopyPreservesRotatedKeysAndRejectsRevokedPayloads()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        string old;
        string current;
        using (var services = Open(storage))
        {
            var manager = services.GetRequiredService<IKeyManager>();
            var initial = manager.GetAllKeys().Single().KeyId;
            var protector = Protector(services);
            old = protector.Protect("first");
            Assert.NotEqual(initial, Rotate(services));
            using var rotated = Open(storage);
            current = Protector(rotated).Protect("second");
            Assert.Equal("first", protector.Unprotect(old));
            Assert.Equal("second", protector.Unprotect(current));
            manager.RevokeKey(initial, "synthetic");
            Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(old));
            Assert.Equal("second", protector.Unprotect(current));
        }
        var backup = CopyRing(storage, "backup");
        Assert.Equal(2, backup.Keys.GetFiles("key-*.xml").Length);
        Assert.Single(backup.Keys.GetFiles("revocation-*.xml"));
        Assert.Single(backup.Keys.Parent!.GetFiles());
        storage.Keys.Parent!.Delete(recursive: true);
        var recovered = CopyRing(backup, "restore");
        using var reopened = Open(recovered);
        var reader = Protector(reopened);
        Assert.Equal("second", reader.Unprotect(current));
        Assert.ThrowsAny<CryptographicException>(() => reader.Unprotect(old));
        Assert.Single(reopened.GetRequiredService<IKeyManager>().GetAllKeys(), key => key.IsRevoked);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("altered")]
    [InlineData("marker")]
    [InlineData("revocation")]
    [InlineData("rollback")]
    [InlineData("inventory")]
    public void UntrustedBackupCannotEstablishItsOwnReference(string damage)
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        using var services = Open(storage);
        var manager = services.GetRequiredService<IKeyManager>();
        var initial = manager.GetAllKeys().Single().KeyId;
        var next = Rotate(services);
        var beforeRevocation = CopyRing(storage, "old");
        manager.RevokeKey(initial);
        var backup = damage == "rollback" ? beforeRevocation : CopyRing(storage, "backup");
        var path = Path.Combine(backup.Keys.FullName, $"key-{next:D}.xml");
        switch (damage)
        {
            case "missing": File.Delete(path); break;
            case "altered": File.AppendAllText(path, " "); break;
            case "marker": File.AppendAllText(backup.Marker, " "); break;
            case "revocation": backup.Keys.GetFiles("revocation-*.xml").Single().Delete(); break;
            case "inventory": File.Delete(storage.Reference); break;
        }
        var recovered = CopyRing(backup, "restore");
        Blocked(recovered);
        Assert.True(File.Exists(recovered.ExternalBlock));
        if (damage == "inventory")
            Assert.False(File.Exists(storage.Reference));
    }

    [Fact]
    public void NewCertificateProtectsNewKeysWhileExistingKeysRequireTheOldCertificate()
    {
        if (!File.Exists(pem)) WritePem(pem);
        var replacement = Path.Combine(temp.FullName, "next.pem");
        WritePem(replacement);
        using var old = ProtectionStorage.LoadCertificate(pem);
        using var current = ProtectionStorage.LoadCertificate(replacement);
        var first = Storage() with { Certificate = old };
        EditorialDataProtection.Initialize(first);
        string previous;
        using (var services = Open(first))
            previous = Protector(services).Protect("old");
        var renewed = first with
        {
            Certificate = current,
            CertificatePath = OperatingSystem.IsLinux() ? replacement : null,
            Historical = [old],
            HistoricalPaths = OperatingSystem.IsLinux() ? [pem] : []
        };
        string latest;
        using (var services = Open(renewed))
        {
            Rotate(services);
            latest = Protector(services).Protect("new");
        }
        var backup = CopyRing(renewed, "backup");
        var restored = CopyRing(backup, "restored");
        using var restoredServices = Open(restored);
        Assert.Equal("old", Protector(restoredServices).Unprotect(previous));
        Assert.Equal("new", Protector(restoredServices).Unprotect(latest));
        using var currentOnly = Reader(current);
        using var oldOnly = Reader(old);
        Assert.Equal("new", Protector(currentOnly).Unprotect(latest));
        Assert.ThrowsAny<CryptographicException>(() => Protector(currentOnly).Unprotect(previous));
        Assert.ThrowsAny<CryptographicException>(() => Protector(oldOnly).Unprotect(latest));
        Blocked(restored with { Historical = [], HistoricalPaths = [] });

        ServiceProvider Reader(System.Security.Cryptography.X509Certificates.X509Certificate2 certificate)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDataProtection().SetApplicationName(restored.Application)
                .PersistKeysToFileSystem(restored.Keys).DisableAutomaticKeyGeneration()
                .UnprotectKeysWithAnyCertificate(certificate);
            return services.BuildServiceProvider();
        }
    }
}
