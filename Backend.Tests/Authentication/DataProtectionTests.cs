using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Xml.Linq;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("bwl-keys-");
    private readonly WebApplicationBuilder host;
    private readonly string root;
    private readonly string pem;

    private readonly Xunit.Abstractions.ITestOutputHelper output;

    public DataProtectionTests(Xunit.Abstractions.ITestOutputHelper output)
    {
        this.output = output;
        host = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing",
            ContentRootPath = temp.CreateSubdirectory("deployment").FullName
        });
        root = temp.CreateSubdirectory("rings").FullName;
        var trust = temp.CreateSubdirectory("trust").FullName;
        host.Configuration["DataProtection:TrustPath"] = trust;
        pem = Path.Combine(temp.FullName, "synthetic.pem");
        host.Configuration["DataProtection:KeysPath"] = root;
        host.Configuration["DataProtection:CertificatePath"] = null;
        foreach (var name in new[] { "Testing", "Staging" })
        {
            var environment = Directory.CreateDirectory(Path.Combine(root, name));
            var keys = environment.CreateSubdirectory("Keys");
            if (OperatingSystem.IsLinux())
            {
                File.SetUnixFileMode(environment.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                File.SetUnixFileMode(keys.FullName, File.GetUnixFileMode(environment.FullName));
            }
        }
        if (OperatingSystem.IsLinux())
        {
            File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.SetUnixFileMode(trust, File.GetUnixFileMode(root));
            WritePem(pem);
            host.Configuration["DataProtection:CertificatePath"] = pem;
        }
    }

    private static void WritePem(string path)
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
        File.WriteAllText(path, certificate.ExportCertificatePem() + "\n" + rsa.ExportPkcs8PrivateKeyPem());
        if (OperatingSystem.IsLinux())
            File.SetUnixFileMode(path, UnixFileMode.UserRead);
    }

    private ProtectionStorage? Resolve() => ProtectionStorage.Resolve(host.Configuration, host.Environment);
    private ProtectionStorage Storage() => Assert.IsType<ProtectionStorage>(Resolve());

    private static ServiceProvider Open(ProtectionStorage? storage)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEditorialDataProtection(storage);
        return services.BuildServiceProvider();
    }

    private static IDataProtector Protector(ServiceProvider services) =>
        services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test");

    private static void Blocked(ProtectionStorage? storage)
    {
        using var services = Open(storage);
        Assert.IsType<ProtectedKeyRepository>(services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlRepository);
        Assert.ThrowsAny<CryptographicException>(() => Protector(services).Protect("test"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("relative")]
    public void InvalidConfigurationCannotFallBack(string? path)
    {
        host.Configuration["DataProtection:KeysPath"] = path;
        Assert.Null(Resolve());
        Blocked(Resolve());
    }

    [Theory]
    [InlineData("deployment")]
    [InlineData("web")]
    [InlineData("repository")]
    [InlineData("traversal")]
    public void RejectsUnsafePaths(string location)
    {
        var path = location == "deployment" ? host.Environment.ContentRootPath : root;
        Directory.CreateDirectory(Path.Combine(path, "Testing", "Keys"));
        if (location == "web") host.Environment.WebRootPath = path;
        if (location == "repository") Directory.CreateDirectory(Path.Combine(path, ".git"));
        if (location == "traversal") path = Path.Combine(path, "..", "rings");
        host.Configuration["DataProtection:KeysPath"] = path;
        Assert.Null(Resolve());
    }

    [Fact]
    public void UnknownEnvironmentCannotChooseAnExistingRing()
    {
        host.Environment.EnvironmentName = "../Testing";
        Assert.Null(Resolve());
    }

    [Fact]
    public void NormalStartupNeverInitializesOrReplacesLostState()
    {
        var storage = Storage();
        Blocked(storage);
        Assert.Empty(storage.Keys.GetFiles());
        Assert.False(File.Exists(storage.Marker));
        EditorialDataProtection.Initialize(storage);
        Assert.Throws<InvalidOperationException>(() => EditorialDataProtection.Initialize(storage));
        storage.Keys.GetFiles("*.xml").Single().Delete();
        Blocked(storage);
        Assert.Throws<IOException>(() => EditorialDataProtection.Initialize(storage));
        File.Delete(storage.Marker);
        Blocked(Storage());
        Assert.Empty(storage.Keys.GetFiles());
        Assert.False(File.Exists(storage.Marker));
    }

    [Fact]
    public void MissingMarkerDoesNotAuthorizeAnotherInstallation()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        File.Delete(storage.Marker);
        Blocked(storage);
        Assert.Throws<InvalidOperationException>(() => EditorialDataProtection.Initialize(storage));
    }

    [Fact]
    public void NativeProtectionSurvivesDeploymentAndIsolatesEnvironments()
    {
        var storage = Storage();
        Assert.Equal("BakedWithLove.Testing", storage.Application);
        EditorialDataProtection.Initialize(storage);
        VerifyXml(storage, OperatingSystem.IsWindows() ? "DpapiXmlDecryptor" : "EncryptedXmlDecryptor");
        string payload;
        using (var first = Open(storage))
            payload = Protector(first).Protect("synthetic");
        host.Environment.ContentRootPath = temp.CreateSubdirectory("deployment2").FullName;
        using var second = Open(Storage());
        Assert.Equal("synthetic", Protector(second).Unprotect(payload));
        host.Environment.EnvironmentName = "Staging";
        var other = Storage();
        Assert.NotEqual(storage.Keys.FullName, other.Keys.FullName);
        EditorialDataProtection.Initialize(other);
        using var isolated = Open(other);
        Assert.ThrowsAny<CryptographicException>(() => Protector(isolated).Unprotect(payload));
        Blocked(storage with { Application = other.Application });
    }

    [Fact]
    public void RsaCertificateProtectsPhysicalKeyAndRequiresMatchingProtector()
    {
        if (!File.Exists(pem)) WritePem(pem);
        using var certificate = ProtectionStorage.LoadCertificate(pem);
        var storage = Storage() with { Certificate = certificate };
        EditorialDataProtection.Initialize(storage);
        VerifyXml(storage, "EncryptedXmlDecryptor");
        using var first = Open(storage);
        var payload = Protector(first).Protect("synthetic");
        var reader = new ServiceCollection();
        reader.AddLogging();
        reader.AddDataProtection().SetApplicationName(storage.Application)
            .PersistKeysToFileSystem(storage.Keys).DisableAutomaticKeyGeneration();
        using var withoutCertificate = reader.BuildServiceProvider();
        Assert.ThrowsAny<CryptographicException>(() => Protector(withoutCertificate).Unprotect(payload));
        using var reloaded = ProtectionStorage.LoadCertificate(pem);
        using var second = Open(storage with { Certificate = reloaded });
        Assert.Equal("synthetic", Protector(second).Unprotect(payload));
        var otherPath = Path.Combine(temp.FullName, "other.pem");
        WritePem(otherPath);
        using var wrong = ProtectionStorage.LoadCertificate(otherPath);
        Blocked(storage with { Certificate = wrong });
    }

    [Fact]
    public void PlaintextCannotReachTheFileRepository()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        using var services = Open(storage);
        var repository = services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.XmlRepository!;
        var plain = new XElement("key", new XElement("masterKey", "synthetic"));
        Assert.Throws<CryptographicException>(() => repository.StoreElement(plain, "plain"));
        Assert.Single(storage.Keys.GetFiles());
    }

    [Fact]
    public void NativeDiscriminatorSeparatesPayloadsEvenWithSharedKeys()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        using var first = Open(storage);
        var payload = Protector(first).Protect("synthetic");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddEditorialDataProtection(storage);
        services.AddDataProtection().SetApplicationName("BakedWithLove.Staging");
        using var other = services.BuildServiceProvider();
        var otherProtector = Protector(other);
        Assert.Equal("ok", otherProtector.Unprotect(otherProtector.Protect("ok")));
        Assert.ThrowsAny<CryptographicException>(() => otherProtector.Unprotect(payload));
    }

    private static void VerifyXml(ProtectionStorage storage, string expected)
    {
        var xml = XElement.Load(Assert.Single(storage.Keys.GetFiles("*.xml")).FullName);
        Assert.Empty(xml.Descendants("masterKey"));
        var encrypted = Assert.Single(xml.Descendants("{http://schemas.asp.net/2015/03/dataProtection}encryptedSecret"));
        Assert.Contains(expected, (string?)encrypted.Attribute("decryptorType"));
        Assert.NotEmpty(encrypted.Elements());
    }

    public void Dispose()
    {
        ((IDisposable)host.Configuration).Dispose();
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                temp.Delete(recursive: true);
                return;
            }
            catch (IOException) when (attempt < 5)
            {
                Thread.Sleep(50);
            }
        }
    }
}
