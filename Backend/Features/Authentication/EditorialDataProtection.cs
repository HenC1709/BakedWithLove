using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;

namespace BakedWithLove.Api.Features.Authentication;

internal static class EditorialDataProtection
{
    internal static void AddEditorialDataProtection(this IServiceCollection services, ProtectionStorage? storage)
    {
        Register(services, storage, initializing: false);
        services.AddSingleton(sp => new KeyRingAvailability(storage, sp.GetService<TimeProvider>() ?? TimeProvider.System,
            sp.GetRequiredService<ILogger<KeyRingAvailability>>()));
        services.AddHostedService(sp => sp.GetRequiredService<KeyRingAvailability>());
        services.AddOptions<KeyManagementOptions>().PostConfigure<KeyRingAvailability>((options, availability) =>
            options.XmlRepository = new ProtectedKeyRepository(storage, false, availability));

        var native = services.Single(d => d.ServiceType == typeof(IDataProtectionProvider) && !d.IsKeyedService);
        var factory = native.ImplementationFactory ?? throw new InvalidOperationException("Proveedor no compatible.");
        services.Remove(native);
        services.AddSingleton<IDataProtectionProvider>(sp => new GuardedProtectionProvider(
            (IDataProtectionProvider)factory(sp), sp.GetRequiredService<KeyRingAvailability>()));
    }

    internal static HashSet<Guid> VerifyPersistedKeys(ProtectionStorage storage, int expected)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        Register(services, storage, initializing: false);
        services.AddDataProtection().DisableAutomaticKeyGeneration();
        using var provider = services.BuildServiceProvider();
        var keys = provider.GetRequiredService<IKeyManager>().GetAllKeys();
        if (keys.Count != expected || !keys.Any(k => !k.IsRevoked && k.ActivationDate <= DateTimeOffset.UtcNow)
            || keys.Any(k => !k.IsRevoked && k.CreateEncryptor() is null))
            throw new CryptographicException();
        return keys.Where(k => !k.IsRevoked).Select(k => k.KeyId).ToHashSet();
    }

    private static void Register(IServiceCollection services, ProtectionStorage? storage, bool initializing)
    {
        var builder = services.AddDataProtection();
        if (storage is null)
        {
            builder.DisableAutomaticKeyGeneration();
        }
        else
        {
            builder.SetApplicationName(storage.Application);
            if (storage.Certificate is { } certificate)
                builder.ProtectKeysWithCertificate(certificate)
                    .UnprotectKeysWithAnyCertificate([certificate, .. storage.Historical]);
            else if (OperatingSystem.IsWindows())
                builder.ProtectKeysWithDpapi(protectToLocalMachine: false);
            else
                throw new InvalidOperationException("Falta el protector de claves.");
        }

        services.PostConfigure<KeyManagementOptions>(options =>
        {
            options.XmlRepository = new ProtectedKeyRepository(storage, initializing);
        });
    }

    internal static int ProvisionInteractive(ProtectionStorage? storage)
    {
        if (storage is null || Console.IsInputRedirected)
            return 1;

        Console.WriteLine($"Primera instalación. Escriba {storage.Application} para autorizarla.");
        if (Console.ReadLine() != storage.Application)
            return 1;

        try
        {
            Initialize(storage);
            Console.WriteLine("Anillo inicializado.");
            return 0;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or CryptographicException or InvalidOperationException)
        {
            Console.Error.WriteLine("No se pudo inicializar el anillo. Revise el almacén antes de continuar.");
            return 1;
        }
    }

    internal static void Initialize(ProtectionStorage storage)
    {
        if (storage.Keys.EnumerateFileSystemInfos().Any())
            throw new InvalidOperationException("El almacén debe estar vacío.");
        if (File.Exists(storage.Block) || File.Exists(storage.ExternalBlock) || File.Exists(storage.Reference))
            throw new IOException("Instalación bloqueada.");

        using var marker = new FileStream(storage.Marker, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        var services = new ServiceCollection();
        services.AddLogging();
        Register(services, storage, initializing: true);
        using var provider = services.BuildServiceProvider();
        var manager = provider.GetRequiredService<IKeyManager>();
        var now = DateTimeOffset.UtcNow;
        var lifetime = provider.GetRequiredService<IOptions<KeyManagementOptions>>().Value.NewKeyLifetime;
        var first = manager.CreateNewKey(now, now.Add(lifetime));
        var persisted = manager.GetAllKeys().Single();
        if (persisted.KeyId != first.KeyId || persisted.CreateEncryptor() is null)
            throw new CryptographicException("No se pudo verificar la clave inicial.");

        using (var writer = new StreamWriter(marker))
            writer.Write($"{storage.Application}|{storage.Protector}|{first.KeyId:D}");
        RingInventory.Initialize(storage, first.KeyId);
    }
}
