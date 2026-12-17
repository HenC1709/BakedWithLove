using System.Security.Cryptography;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Logging.Abstractions;

namespace BakedWithLove.Api.Features.Authentication;

internal sealed class ProtectedKeyRepository(ProtectionStorage? storage, bool initializing,
    KeyRingAvailability? availability = null) : IXmlRepository
{
    private readonly FileSystemXmlRepository? files = storage is null ? null
        : new FileSystemXmlRepository(storage.Keys, NullLoggerFactory.Instance);

    private static CryptographicException InvalidRing() => new("Almacén criptográfico no disponible.");

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        if (storage is null || files is null || File.Exists(storage.Block)
            || File.GetAttributes(storage.Keys.FullName).HasFlag(FileAttributes.ReparsePoint))
            throw InvalidRing();

        string? initial = null;
        if (!initializing)
        {
            RingInventory.Verify(storage);
            if (!File.Exists(storage.Marker) || File.GetAttributes(storage.Marker).HasFlag(FileAttributes.ReparsePoint))
                throw InvalidRing();
            var record = File.ReadAllText(storage.Marker).Split('|');
            if (record.Length != 3 || record[0] != storage.Application || !storage.Accepts(record[1])
                || !Guid.TryParseExact(record[2], "D", out _))
                throw InvalidRing();
            initial = record[2];
        }

        if (storage.Keys.EnumerateFileSystemInfos().Any(file => file.Attributes.HasFlag(FileAttributes.ReparsePoint)))
            throw InvalidRing();
        var elements = files.GetAllElements();
        foreach (var element in elements)
            Validate(element);
        if (!initializing && !elements.Any(e => e.Name == "key" && (string?)e.Attribute("id") == initial))
            throw InvalidRing();
        return elements;
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        Validate(element);
        if (initializing)
        {
            if (GetAllElements().Count != 0)
                throw InvalidRing();
            files!.StoreElement(element, friendlyName);
            return;
        }
        if (availability is null || storage is null)
            throw InvalidRing();
        availability.Write(() => RingInventory.Append(storage, friendlyName, element,
            () => files!.StoreElement(element, friendlyName)));
    }

    private void Validate(XElement element)
    {
        if (element.Name == "revocation")
            return;
        var expected = storage?.Certificate is null ? "DpapiXmlDecryptor" : "EncryptedXmlDecryptor";
        var secret = element.Descendants("{http://schemas.asp.net/2015/03/dataProtection}encryptedSecret").SingleOrDefault();
        var decryptor = (string?)secret?.Attribute("decryptorType");
        if (element.Name != "key" || element.Descendants("masterKey").Any()
            || decryptor?.StartsWith($"Microsoft.AspNetCore.DataProtection.XmlEncryption.{expected},",
                StringComparison.Ordinal) != true)
            throw InvalidRing();
    }
}
