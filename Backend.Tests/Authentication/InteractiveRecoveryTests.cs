using System.Diagnostics;
using System.Net;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    private const string EnvironmentConfirmation = "BakedWithLove.Testing";
    private const string LoginName = "synthetic";

    private Task<bool> InteractiveRecovery(WebApplication app, string command, string[] answers,
        TextWriter terminal, Action<string>? show = null) =>
        RecoveryConsole.ExecuteAsync(command, app.Services, Storage(), InitialPath, Keys(answers), terminal,
            show ?? (_ => throw new InvalidOperationException("Entrega inesperada.")));

    [Fact]
    public async Task InteractiveRecoverySeparatesOperatorAndHolderAndRequiresNewLogin()
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        var logs = new RecoveryLogs();
        app.Services.GetRequiredService<ILoggerFactory>().AddProvider(logs);
        var jar = new CookieContainer();
        using var client = HttpsClient(app, certificate, jar);
        await LoginAsEditor(client);
        using var prompts = new StringWriter();
        var delivered = new List<string>();
        Assert.True(await InteractiveRecovery(app, RecoveryConsole.Issue,
            [EnvironmentConfirmation, LoginName, LoginName, "DOS CANALES", "EMITIR"], prompts, delivered.Add));
        var code = Assert.Single(delivered);
        Assert.DoesNotContain("contraseña", prompts.ToString());
        using var live = await client.GetAsync(SessionPath);
        await CheckSession(live);
        using var holder = new StringWriter();
        Assert.True(await InteractiveRecovery(app, RecoveryConsole.Reset,
            [LoginName, code, NewPassword, NewPassword], holder));
        var output = prompts.ToString() + holder + logs.Read();
        string[] secrets = [code, NewPassword, TestPassword];
        var leaked = secrets.Any(s => output.Contains(s, StringComparison.Ordinal));
        Assert.False(leaked);
        Assert.DoesNotContain("EMITIR", holder.ToString());
        Assert.DoesNotContain("REVOCAR", holder.ToString());
        Assert.False(await InteractiveRecovery(app, RecoveryConsole.Reset,
            [LoginName, code, WrongPassword, WrongPassword], holder));
        await RejectedSession(client, jar);
        var csrf = await RequestToken(client);
        await Denied(client, csrf, TestPassword);
        using var login = await Submit(client, csrf, password: NewPassword);
        await CheckSession(login);
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
    }

    [Theory]
    [InlineData("environment")]
    [InlineData("channels")]
    [InlineData("account")]
    [InlineData("cancel-issue")]
    [InlineData("cancel-reset")]
    [InlineData("cancel-revoke")]
    [InlineData("mismatch")]
    public async Task InteractiveRecoveryAbandonedInputLeavesPriorStateIntact(string reason)
    {
        using var certificate = LoopbackCertificate();
        await using var app = await StartAuthentication(certificate);
        using var client = HttpsClient(app, certificate, new CookieContainer());
        await LoginAsEditor(client);
        var code = await Issue(Recovery(app));
        using var db = InitialDb();
        var before = await AccountState(db);
        var pending = (await db.UserTokens.AsNoTracking().SingleAsync()).Value;
        using var terminal = new StringWriter();
        const string esc = "\u001b";
        var command = reason switch
        {
            "cancel-reset" or "mismatch" => RecoveryConsole.Reset,
            "cancel-revoke" => RecoveryConsole.Revoke,
            _ => RecoveryConsole.Issue
        };
        string[] answers = reason switch
        {
            "environment" => ["BakedWithLove.Production"],
            "channels" => [EnvironmentConfirmation, LoginName, LoginName, "NO"],
            "account" => [EnvironmentConfirmation, LoginName, "another"],
            "cancel-reset" => [LoginName, code, NewPassword, esc],
            "cancel-revoke" => [EnvironmentConfirmation, LoginName, esc],
            "cancel-issue" => [EnvironmentConfirmation, LoginName, LoginName, "DOS CANALES", esc],
            _ => [LoginName, code, NewPassword, WrongPassword]
        };
        if (reason.StartsWith("cancel", StringComparison.Ordinal))
            await Assert.ThrowsAsync<OperationCanceledException>(() => InteractiveRecovery(app, command, answers, terminal));
        else
            Assert.False(await InteractiveRecovery(app, command, answers, terminal));
        var after = await AccountState(db);
        Assert.True(before.PasswordHash == after.PasswordHash && before.SecurityStamp == after.SecurityStamp);
        Assert.True((await db.UserTokens.AsNoTracking().SingleAsync()).Value == pending);
        using var response = await client.GetAsync(SessionPath);
        await CheckSession(response);
        Assert.True(await InteractiveRecovery(app, RecoveryConsole.Revoke,
            [EnvironmentConfirmation, LoginName, LoginName, "REVOCAR"], terminal));
        Assert.False(await Recovery(app).ResetAsync(Account, code, NewPassword));
    }

    [Theory]
    [InlineData(RecoveryConsole.Issue)]
    [InlineData(RecoveryConsole.Revoke)]
    [InlineData(RecoveryConsole.Reset)]
    [InlineData("--recover-password=unexpected")]
    public async Task InteractiveRecoveryRefusesRedirectionWithoutOutput(string command)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.ArgumentList.Add(typeof(RecoveryConsole).Assembly.Location);
        start.ArgumentList.Add(command);
        start.Environment["DOTNET_ENVIRONMENT"] = "Testing";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Testing";
        start.Environment["Storage__DatabasePath"] = InitialPath;
        start.Environment["DataProtection__KeysPath"] = root;
        start.Environment["DataProtection__TrustPath"] = Storage().TrustPath;
        using var process = Process.Start(start)!;
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(1, process.ExitCode);
            Assert.Empty(await process.StandardOutput.ReadToEndAsync());
            Assert.Empty(await process.StandardError.ReadToEndAsync());
            Assert.False(File.Exists(InitialPath));
        }
        finally
        {
            if (!process.HasExited)
                process.Kill();
        }
    }
}
