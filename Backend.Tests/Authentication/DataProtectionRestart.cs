using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using BakedWithLove.Api.Features.Authentication;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Theory]
    [InlineData("absent")]
    [InlineData("nested")]
    [InlineData("parent")]
    public void TrustCannotBeDerivedFromTheRing(string invalid)
    {
        host.Configuration["DataProtection:TrustPath"] = invalid switch
        {
            "nested" => Path.Combine(root, "Testing"),
            "parent" => temp.FullName,
            _ => null
        };
        Assert.Null(Resolve());
    }

    [Fact]
    public async Task IndependentBlockSurvivesProcessRestartWhenLocalMarkerCannotBeWritten()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        var folder = storage.Keys.Parent!;
        var key = storage.Keys.GetFiles("*.xml").Single().FullName;
        var original = File.ReadAllBytes(key);
        FileSystemAccessRule? deny = null;
        UnixFileMode mode = default;
        if (OperatingSystem.IsWindows())
        {
            using var user = WindowsIdentity.GetCurrent();
            deny = new FileSystemAccessRule(user.User!, FileSystemRights.CreateFiles, AccessControlType.Deny);
            var acl = folder.GetAccessControl();
            acl.AddAccessRule(deny);
            folder.SetAccessControl(acl);
        }
        else if (OperatingSystem.IsLinux())
        {
            mode = File.GetUnixFileMode(folder.FullName);
            File.SetUnixFileMode(folder.FullName, mode & ~UnixFileMode.UserWrite);
        }
        try
        {
            Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(storage.Block, "probe"));
            await RunApi(storage, async (process, token) =>
            {
                await Expect(process, "Protección privada disponible.", token);
                File.AppendAllText(key, " ");
                await Expect(process, "Estado Blocked.", token);
                await Expect(process, "una sola ubicación", token);
                Assert.False(File.Exists(storage.Block));
                Assert.True(File.Exists(storage.ExternalBlock));
            });
        }
        finally
        {
            if (OperatingSystem.IsWindows())
            {
                var acl = folder.GetAccessControl();
                acl.RemoveAccessRuleSpecific(deny!);
                folder.SetAccessControl(acl);
            }
            else if (OperatingSystem.IsLinux())
                File.SetUnixFileMode(folder.FullName, mode);
        }

        File.WriteAllBytes(key, original);
        await RunApi(storage, (process, token) => Expect(process, "Estado Blocked.", token));
        Blocked(storage);
    }

    [Fact]
    public async Task ReplacingEntireStoppedRingAndMarkerCannotOverrideExternalInventory()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        await RunApi(storage, (process, token) => Expect(process, "Protección privada disponible.", token));
        var original = File.ReadAllBytes(storage.Reference);
        var replacement = storage with
        {
            Keys = temp.CreateSubdirectory("replacement").CreateSubdirectory("Keys"),
            TrustPath = temp.CreateSubdirectory("untrusted").FullName
        };
        EditorialDataProtection.Initialize(replacement);
        storage.Keys.Parent!.Delete(recursive: true);
        Directory.Move(replacement.Keys.Parent!.FullName, storage.Keys.Parent.FullName);
        File.Copy(replacement.Reference, Path.Combine(storage.Keys.Parent.FullName, "fake.inventory"));
        await RunApi(storage, (process, token) => Expect(process, "Estado Blocked.", token));
        Assert.Equal(original, File.ReadAllBytes(storage.Reference));
        Blocked(storage);
    }

    private async Task RunApi(ProtectionStorage storage, Func<Process, CancellationToken, Task> check,
        string? tlsPath = null)
    {
        var options = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        options.ArgumentList.Add(typeof(ProtectionStorage).Assembly.Location);
        options.ArgumentList.Add("--urls");
        options.ArgumentList.Add(tlsPath == null ? "http://127.0.0.1:0" : "https://127.0.0.1:0");
        options.Environment["DOTNET_ENVIRONMENT"] = "Testing";
        options.Environment["ASPNETCORE_ENVIRONMENT"] = "Testing";
        options.Environment["DataProtection__KeysPath"] = root;
        options.Environment["DataProtection__TrustPath"] = storage.TrustPath;
        options.Environment["DataProtection__CertificatePath"] = storage.CertificatePath;
        options.Environment["Storage__DatabasePath"] = Path.Combine(temp.FullName, "unused.db");
        if (tlsPath != null)
        {
            options.Environment["Kestrel__Certificates__Default__Path"] = tlsPath;
            options.Environment["Storage__DatabasePath"] = Path.Combine(temp.FullName, "synthetic.db");
            options.Environment["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information";
        }
        using var process = Process.Start(options)!;
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        try
        {
            await check(process, limit.Token);
        }
        finally
        {
            if (!process.HasExited)
                process.Kill();
            await process.WaitForExitAsync();
        }
    }

    private static async Task Expect(Process process, string expected, CancellationToken token)
    {
        while (await process.StandardOutput.ReadLineAsync(token) is { } line)
        {
            if (line.Contains(expected, StringComparison.Ordinal))
                return;
            Assert.DoesNotContain("Protección privada disponible.", line);
            Assert.DoesNotContain("Estado Blocked.", line);
        }
        Assert.Fail("La API terminó antes de presentar el estado esperado.");
    }
}
