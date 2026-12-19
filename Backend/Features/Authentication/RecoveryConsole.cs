using BakedWithLove.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace BakedWithLove.Api.Features.Authentication;

internal static class RecoveryConsole
{
    internal const string Issue = "--issue-recovery";
    internal const string Revoke = "--revoke-recovery";
    internal const string Reset = "--recover-password";

    internal static bool IsCommand(string argument) =>
        argument.StartsWith(Issue, StringComparison.OrdinalIgnoreCase)
        || argument.StartsWith(Revoke, StringComparison.OrdinalIgnoreCase)
        || argument.StartsWith(Reset, StringComparison.OrdinalIgnoreCase);

    internal static async Task<int> RunAsync(string[] args)
    {
        if (args is not [Issue or Revoke or Reset] || !Environment.UserInteractive
            || Console.IsInputRedirected || Console.IsOutputRedirected || Console.IsErrorRedirected)
            return 1;

        try
        {
            var builder = WebApplication.CreateBuilder(Array.Empty<string>());
            builder.Logging.ClearProviders();
            var storage = ProtectionStorage.Resolve(builder.Configuration, builder.Environment);
            var path = builder.Configuration["Storage:DatabasePath"];
            if (storage != null && path != null && Path.IsPathFullyQualified(path) && File.Exists(path))
            {
                AdministratorProvisioning.Configure(builder, storage, path);
                await using var app = builder.Build();
                var previous = Console.TreatControlCAsInput;
                bool confirmed;
                try
                {
                    Console.TreatControlCAsInput = true;
                    confirmed = await ExecuteAsync(args[0], app.Services, storage, path, () => Console.ReadKey(true),
                        Console.Out, ShowOnce);
                }
                finally
                {
                    Console.TreatControlCAsInput = previous;
                }
                if (confirmed)
                {
                    Console.WriteLine(args[0] switch
                    {
                        Issue => "Emisión confirmada.",
                        Revoke => "Revocación confirmada.",
                        _ => "Contraseña actualizada. Inicie sesión de forma ordinaria."
                    });
                    return 0;
                }
            }
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("Entrada cancelada.");
            return 1;
        }
        catch (Exception)
        {
            // No exponer excepciones, credenciales ni identificadores.
        }
        Console.Error.WriteLine("Operación no confirmada. Verifique el estado antes de reintentar.");
        return 1;
    }

    private static void ShowOnce(string code)
    {
        // Única salida del secreto, separada del diagnóstico y sin redirecciones.
        Console.Clear();
        try
        {
            Console.WriteLine("Código emitido. Pulse una tecla para ocultarlo.");
            Console.WriteLine(code);
            Console.ReadKey(true);
        }
        finally
        {
            Console.Clear();
        }
    }

    internal static async Task<bool> ExecuteAsync(string command, IServiceProvider services,
        ProtectionStorage storage, string path, Func<ConsoleKeyInfo> readKey, TextWriter terminal,
        Action<string> deliver)
    {
        if (command is not (Issue or Revoke or Reset)
            || storage.Application != "BakedWithLove." + services.GetRequiredService<IWebHostEnvironment>().EnvironmentName)
            return false;

        var availability = services.GetRequiredService<KeyRingAvailability>();
        availability.Refresh();
        availability.RequireAvailable();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<BakedWithLoveDbContext>();
        if (!ProvisioningDatabase.Preflight(db, path, initial: false))
            return false;

        string Read(string prompt) => AdministratorProvisioning.Read(prompt, readKey, terminal);
        terminal.WriteLine($"Entorno {storage.Application}. Entrada oculta. Esc cancela antes de confirmar.");
        if (command != Reset && Read("Operador. Repita el identificador de entorno.") != storage.Application)
            return false;

        var name = Read("Usuario del titular");
        if (string.IsNullOrWhiteSpace(name))
            return false;

        // Terminar la interacción antes de abrir la transacción de G2.
        string? code = null;
        string? password = null;
        if (command == Reset)
        {
            code = Read("Código de recuperación");
            password = Read("Nueva contraseña de 15 a 128 caracteres");
            if (Read("Repita la contraseña y pulse Enter para confirmar") != password)
                return false;
        }
        else
        {
            if (Read("Confirme el titular repitiendo su usuario") != name)
                return false;
            if (command == Issue && Read("Tras verificar dos canales independientes escriba DOS CANALES") != "DOS CANALES")
                return false;
            var confirmation = command == Issue ? "EMITIR" : "REVOCAR";
            if (Read($"Para confirmar escriba {confirmation}") != confirmation)
                return false;
        }

        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByNameAsync(name);
        if (user == null)
            return false;

        var recovery = services.GetRequiredService<AdministrativeRecovery>();
        if (command == Reset)
            return await recovery.ResetAsync(user.Id, code!, password!);
        if (command == Revoke)
            return await recovery.RevokeAsync(user.Id);

        var issued = await recovery.IssueAsync(user.Id);
        if (issued == null)
            return false;
        deliver(issued);
        return true;
    }
}
