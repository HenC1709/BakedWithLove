using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using BakedWithLove.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BakedWithLove.Api.Features.Authentication;

internal static class AdministratorProvisioning
{
    internal const string Command = "--provision-admin";
    private static readonly string[] Permissions = [EditorialIdentity.Edit, EditorialIdentity.Publish, EditorialIdentity.Availability];

    internal static bool IsCommand(string argument) =>
        argument.StartsWith(Command, StringComparison.OrdinalIgnoreCase);

    internal static async Task<int> RunAsync(string[] args)
    {
        if (args is not [Command] || Console.IsInputRedirected || Console.IsOutputRedirected
            || Console.IsErrorRedirected || !Environment.UserInteractive)
            return 1;

        try
        {
            var builder = WebApplication.CreateBuilder(Array.Empty<string>());
            builder.Logging.ClearProviders();
            var storage = ProtectionStorage.Resolve(builder.Configuration, builder.Environment);
            var path = builder.Configuration["Storage:DatabasePath"];
            if (storage != null && !string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                Configure(builder, storage, path);
                await using var app = builder.Build();
                if (await ExecuteAsync(app.Services, storage, path, () => Console.ReadKey(intercept: true), Console.Out))
                {
                    Console.WriteLine("Cuenta administrativa creada.");
                    return 0;
                }
            }
        }
        catch (Exception)
        {
            // Nunca imprimir excepciones, datos del titular, credenciales ni rutas.
        }
        Console.Error.WriteLine("Alta no confirmada. Verifique el estado de la instalación antes de reintentar.");
        return 1;
    }

    internal static void Configure(WebApplicationBuilder builder, ProtectionStorage storage, string path)
    {
        builder.Services.AddEditorialDataProtection(storage);
        builder.Services.AddAuthentication();
        builder.Services.AddEditorialIdentity();
        builder.Services.AddDbContext<BakedWithLoveDbContext>(options =>
            options.UseSqlite(ProvisioningDatabase.ConnectionString(path, SqliteOpenMode.ReadWrite)));
    }

    internal static async Task<bool> ExecuteAsync(IServiceProvider services, ProtectionStorage storage,
        string path, Func<ConsoleKeyInfo> readKey, TextWriter terminal)
    {
        try
        {
            if (!Path.IsPathFullyQualified(path) || !File.Exists(path)
                || storage.Application != "BakedWithLove." + services.GetRequiredService<IWebHostEnvironment>().EnvironmentName)
                return false;
            var canonical = Path.GetFullPath(path);
            var key = OperatingSystem.IsWindows() ? canonical.ToUpperInvariant() : canonical;
            var suffix = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
            using var exclusive = new Mutex(false, "BWL-Initial-" + suffix, out var first);
            if (!first)
                return false;

            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
            var availability = services.GetRequiredService<KeyRingAvailability>();
            availability.Refresh();
            availability.RequireAvailable();
            if (!ProvisioningDatabase.Preflight(db, path))
                return false;

            var permissions = string.Join(" ", Permissions);
            terminal.WriteLine("Alta inicial local. Entrada oculta. Esc cancela.");
            if (Read($"Confirme el entorno escribiendo {storage.Application}", readKey, terminal) != storage.Application)
                return false;
            var name = Read("Usuario del titular verificado", readKey, terminal);
            if (string.IsNullOrWhiteSpace(name) || name.Length > 256
                || Read("Confirme el titular repitiendo su usuario", readKey, terminal) != name
                || Read($"Autorice los permisos escribiendo {permissions}", readKey, terminal) != permissions)
                return false;
            var password = Read("Contraseña del titular (15 a 128 caracteres)", readKey, terminal);
            if (!EditorialPassword.ValidLength(password)
                || Read("Repita la contraseña", readKey, terminal) != password)
                return false;

            availability.Refresh();
            availability.RequireAvailable();
            await db.Database.OpenConnectionAsync();
            await db.Database.ExecuteSqlRawAsync("PRAGMA synchronous=FULL");
            await using var transaction = await db.Database.BeginTransactionAsync();
            if (!ProvisioningDatabase.Ready(db, (SqliteTransaction)transaction.GetDbTransaction()))
                return false;
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = name, IsActive = true };
            if (!(await users.CreateAsync(user, password)).Succeeded || !user.LockoutEnabled)
                return false;
            var claims = Permissions.Select(permission => new Claim(EditorialIdentity.PermissionClaim, permission));
            if (!(await users.AddClaimsAsync(user, claims)).Succeeded)
                return false;
            availability.Refresh();
            availability.RequireAvailable();
            await transaction.CommitAsync();
            return true;
        }
        catch (Exception)
        {
            // El contexto se descarta y la transacción sin confirmar se revierte al salir.
            return false;
        }
    }

    internal static string Read(string prompt, Func<ConsoleKeyInfo> readKey, TextWriter terminal)
    {
        terminal.WriteLine(prompt);
        Span<char> buffer = stackalloc char[256];
        var length = 0;
        try
        {
            while (true)
            {
                var key = readKey();
                if (key.Key == ConsoleKey.Enter)
                    return new string(buffer[..length]);
                if (key.Key == ConsoleKey.Escape || key.KeyChar == '\u0003')
                    throw new OperationCanceledException();
                if (key.Key == ConsoleKey.Backspace)
                {
                    if (length > 0 && char.IsLowSurrogate(buffer[--length])
                        && length > 0 && char.IsHighSurrogate(buffer[length - 1]))
                        length--;
                    continue;
                }
                if (char.IsControl(key.KeyChar) || length == buffer.Length)
                    throw new ArgumentException();
                buffer[length++] = key.KeyChar;
            }
        }
        finally
        {
            buffer.Clear();
        }
    }
}
