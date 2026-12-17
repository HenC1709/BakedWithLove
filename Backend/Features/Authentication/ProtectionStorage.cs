using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;

[assembly: InternalsVisibleTo("BakedWithLove.Api.Tests")]

namespace BakedWithLove.Api.Features.Authentication;

internal sealed record ProtectionStorage(string Application, DirectoryInfo Keys, X509Certificate2? Certificate,
    string TrustPath)
{
    internal string Reference => Path.Combine(TrustPath, Application + ".inventory");
    internal string ExternalBlock => Path.Combine(TrustPath, Application + ".blocked");
    internal X509Certificate2[] Historical { get; init; } = [];
    internal string[] HistoricalPaths { get; init; } = [];

    internal bool Accepts(string identity) => identity == Protector
        || Historical.Any(c => c.GetCertHashString(HashAlgorithmName.SHA256) == identity);

    internal string Marker => Path.Combine(Keys.Parent!.FullName, "initial-key");
    internal string Block => Path.Combine(Keys.Parent!.FullName, "protection.blocked");
    internal string? CertificatePath { get; init; }
    internal string Protector
    {
        get
        {
            if (Certificate != null)
                return Certificate.GetCertHashString(HashAlgorithmName.SHA256);
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException();
            using var identity = WindowsIdentity.GetCurrent();
            return identity.User?.Value ?? throw new CryptographicException("Identidad no disponible.");
        }
    }

    internal static ProtectionStorage? Resolve(IConfiguration configuration, IWebHostEnvironment host)
    {
        try
        {
            var environment = host.EnvironmentName;
            if (environment is not ("Development" or "Testing" or "Staging" or "Production"))
                return null;

            var root = configuration["DataProtection:KeysPath"];
            if (!IsExternal(root, host) || !Directory.Exists(root))
                return null;
            var trust = configuration["DataProtection:TrustPath"];
            if (!IsExternal(trust, host) || !Directory.Exists(trust)
                || Within(trust, root) || Within(root, trust))
                return null;

            var keys = new DirectoryInfo(Path.Combine(root, environment, "Keys"));
            if (!IsExternal(keys.Parent!.FullName, host) || keys.Exists && !IsExternal(keys.FullName, host))
                return null;

            var name = $"BakedWithLove.{environment}";
            var pem = configuration["DataProtection:CertificatePath"];
            var previous = configuration.GetSection("DataProtection:PreviousCertificatePaths")
                .GetChildren().Select(c => c.Value ?? "").ToArray();
            if (OperatingSystem.IsWindows())
                return pem is null && previous.Length == 0 ? new(name, keys, null, trust) : null;

            if (!OperatingSystem.IsLinux() || pem is null || !Private(trust)
                || previous.Append(pem).Any(path => !IsExternal(path, host) || !File.Exists(path)
                    || Within(path, root) || Within(path, trust) || !Private(path)) || !Private(root)
                || keys.Exists && !Private(keys.FullName) || !Private(keys.Parent!.FullName))
                return null;

            return new(name, keys, LoadCertificate(pem), trust)
            {
                CertificatePath = pem,
                HistoricalPaths = previous,
                Historical = previous.Select(path => LoadCertificate(path, historical: true)).ToArray()
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or CryptographicException or NotSupportedException)
        {
            return null;
        }
    }

    internal static X509Certificate2 LoadCertificate(string pem, bool historical = false)
    {
        var certificate = X509Certificate2.CreateFromPemFile(pem);
        using var rsa = certificate.GetRSAPrivateKey();
        if (rsa is { KeySize: >= 2048 } && certificate.NotBefore <= DateTime.Now
            && (historical || DateTime.Now < certificate.NotAfter))
            return certificate;

        certificate.Dispose();
        throw new CryptographicException("Certificado RSA no válido.");
    }

    internal static bool Private(string path) =>
        OperatingSystem.IsLinux() && ((int)File.GetUnixFileMode(path) & 0x3f) == 0;

    private static bool Within(string path, string parent)
    {
        var relative = Path.GetRelativePath(parent, path);
        return !Path.IsPathRooted(relative) && relative != ".."
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static bool IsExternal(string? path, IWebHostEnvironment host)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)
            || path.Replace('\\', '/').Split('/').Contains("..")
            || OperatingSystem.IsWindows() && (path[1] != ':'
                || path[2..].Contains(':') || path.Split('/', '\\').Any(p => p.EndsWith('.') || p.EndsWith(' '))))
            return false;

        foreach (var forbidden in new[] { host.ContentRootPath, host.WebRootPath, AppContext.BaseDirectory })
            if (!string.IsNullOrEmpty(forbidden) && Within(path, forbidden))
                return false;

        for (var item = new DirectoryInfo(path); item != null; item = item.Parent)
        {
            if (File.GetAttributes(item.FullName).HasFlag(FileAttributes.ReparsePoint)
                || Path.Exists(Path.Combine(item.FullName, ".git")))
                return false;
        }
        return true;
    }
}
