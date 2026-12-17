using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Fact]
    public async Task BackgroundInspectionBlocksWithoutPrivateTrafficAndKeepsPublicProbesAlive()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        host.Logging.ClearProviders();
        host.Configuration["Storage:DatabasePath"] = Path.Combine(temp.FullName, "absent.db");
        host.Services.AddEditorialDataProtection(storage);
        await using var app = host.Build();
        app.MapHealthEndpoints();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        var monitor = app.Services.GetRequiredService<KeyRingAvailability>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (monitor.State == PrivateProtectionState.Unknown)
            await Task.Delay(50, timeout.Token);
        Assert.Equal(PrivateProtectionState.Available, monitor.State);
        var protector = app.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("hosted");
        var payload = protector.Protect("cached");
        storage.Keys.GetFiles("*.xml").Single().Delete();
        File.Delete(storage.Marker);
        while (monitor.State != PrivateProtectionState.Blocked)
            await Task.Delay(50, timeout.Token);
        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(payload));
        Assert.Empty(storage.Keys.GetFiles());
        Assert.False(File.Exists(storage.Marker));
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var health = await client.GetAsync("/api/health", timeout.Token);
        using var ready = await client.GetAsync("/api/ready", timeout.Token);
        Assert.Equal(System.Net.HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("{\"status\":\"ok\"}", await health.Content.ReadAsStringAsync(timeout.Token));
        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.True(ready.Headers.CacheControl?.NoStore);
        Assert.Equal("{\"status\":\"unavailable\"}", await ready.Content.ReadAsStringAsync(timeout.Token));
        await app.StopAsync(timeout.Token);
    }

    private sealed class ManualClock : TimeProvider
    {
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Time.Ticks;
        internal TimeSpan Time { get; set; }
    }

    private sealed class DiagnosticLog : ILogger<KeyRingAvailability>
    {
        internal List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception) + exception);
    }

    [Theory]
    [InlineData("directory")]
    [InlineData("empty")]
    [InlineData("both")]
    [InlineData("marker")]
    [InlineData("invalidXml")]
    [InlineData("substitution")]
    [InlineData("extra")]
    public void LossOrReplacementBlocksCachedKeysAndSurvivesRestart(string failure)
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        using var services = Open(storage);
        var monitor = services.GetRequiredService<KeyRingAvailability>();
        var protector = Protector(services).CreateProtector("nested");
        var payload = protector.Protect("synthetic");
        var xml = storage.Keys.GetFiles("*.xml").Single().FullName;
        var original = File.ReadAllBytes(xml);
        var marker = File.ReadAllBytes(storage.Marker);
        var moved = Path.Combine(temp.FullName, "original");
        var extra = Path.Combine(storage.Keys.FullName, "key-extra.xml");
        switch (failure)
        {
            case "directory": Directory.Move(storage.Keys.FullName, moved); break;
            case "empty": File.Delete(xml); break;
            case "both": File.Delete(xml); File.Delete(storage.Marker); break;
            case "marker": File.WriteAllText(storage.Marker, "other"); break;
            case "invalidXml": File.WriteAllText(xml, "<key"); break;
            case "substitution": File.AppendAllText(xml, " "); break;
            case "extra": File.Copy(xml, extra); break;
        }

        monitor.Refresh();
        Assert.Equal(PrivateProtectionState.Blocked, monitor.State);
        Assert.ThrowsAny<CryptographicException>(() => protector.Protect("new"));
        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(payload));
        Assert.True(File.Exists(storage.Block));
        if (failure == "directory")
        {
            Assert.False(Directory.Exists(storage.Keys.FullName));
            Directory.Move(moved, storage.Keys.FullName);
        }
        if (failure is "empty" or "both")
            Assert.Empty(storage.Keys.GetFiles());
        if (failure == "both")
            Assert.False(File.Exists(storage.Marker));
        File.Delete(extra);
        File.WriteAllBytes(xml, original);
        File.WriteAllBytes(storage.Marker, marker);
        monitor.Refresh();
        Assert.Equal(PrivateProtectionState.Blocked, monitor.State);
        Blocked(Storage());
    }

    [Fact]
    public void LossAlsoPreventsNativeKeyManagerFromRecreatingTheRing()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        using var services = Open(storage);
        Protector(services).Protect("loaded");
        storage.Keys.GetFiles("*.xml").Single().Delete();
        File.Delete(storage.Marker);
        var manager = services.GetRequiredService<IKeyManager>();
        var now = DateTimeOffset.UtcNow;
        Assert.ThrowsAny<CryptographicException>(() => manager.CreateNewKey(now, now.AddDays(90)));
        Assert.Empty(storage.Keys.GetFiles());
        Assert.False(File.Exists(storage.Marker));
        Assert.Equal(PrivateProtectionState.Blocked, services.GetRequiredService<KeyRingAvailability>().State);
    }

    [Fact]
    public void ASecondValidInstallationCannotReplaceTheLiveOne()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        using var services = Open(storage);
        var cached = Protector(services);
        var payload = cached.Protect("original");
        var other = storage with
        {
            Keys = temp.CreateSubdirectory("separate").CreateSubdirectory("Keys"),
            TrustPath = temp.CreateSubdirectory("other-trust").FullName
        };
        EditorialDataProtection.Initialize(other);
        storage.Keys.GetFiles("*.xml").Single().Delete();
        var replacement = other.Keys.GetFiles("*.xml").Single();
        replacement.CopyTo(Path.Combine(storage.Keys.FullName, replacement.Name));
        File.Copy(other.Marker, storage.Marker, overwrite: true);
        var monitor = services.GetRequiredService<KeyRingAvailability>();
        monitor.Refresh();
        Assert.Equal(PrivateProtectionState.Blocked, monitor.State);
        Assert.ThrowsAny<CryptographicException>(() => cached.Unprotect(payload));
    }

    [Fact]
    public void StaleSuccessExpiresEvenWhenTheProviderHasCachedKeys()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        var clock = new ManualClock();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddEditorialDataProtection(storage);
        using var provider = services.BuildServiceProvider();
        var monitor = provider.GetRequiredService<KeyRingAvailability>();
        var protector = Protector(provider);
        Assert.Equal(PrivateProtectionState.Unknown, monitor.State);
        monitor.Refresh();
        var payload = protector.Protect("cached");
        clock.Time = TimeSpan.FromSeconds(10);
        Assert.Equal(PrivateProtectionState.Unavailable, monitor.State);
        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(payload));
        monitor.Refresh();
        Assert.Equal("cached", protector.Unprotect(payload));
    }

    [Fact]
    public void ExclusiveFileLockRecoversOnlyAfterSuccessfulInspection()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        using var services = Open(storage);
        var monitor = services.GetRequiredService<KeyRingAvailability>();
        var protector = Protector(services);
        var payload = protector.Protect("cached");
        using (storage.Keys.GetFiles("*.xml").Single().Open(FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            monitor.Refresh();
            Assert.Equal(PrivateProtectionState.Unavailable, monitor.State);
            Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(payload));
        }
        Assert.ThrowsAny<CryptographicException>(() => protector.Protect("new"));
        monitor.Refresh();
        Assert.Equal("cached", protector.Unprotect(payload));
        Assert.False(File.Exists(storage.Block));
    }

    [Fact]
    public void OperatingSystemWriteDenialBlocksAnAlreadyLoadedProvider()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        using var services = Open(storage);
        var monitor = services.GetRequiredService<KeyRingAvailability>();
        var protector = Protector(services);
        var payload = protector.Protect("cached");
        FileSystemAccessRule? deny = null;
        UnixFileMode mode = default;
        if (OperatingSystem.IsWindows())
        {
            var restricted = storage.Keys.GetAccessControl();
            using var user = WindowsIdentity.GetCurrent();
            deny = new FileSystemAccessRule(user.User!, FileSystemRights.CreateFiles, AccessControlType.Deny);
            restricted.AddAccessRule(deny);
            storage.Keys.SetAccessControl(restricted);
        }
        else if (OperatingSystem.IsLinux())
        {
            var path = storage.Keys.FullName;
            mode = File.GetUnixFileMode(path);
            File.SetUnixFileMode(path, mode & ~UnixFileMode.UserWrite);
        }
        else throw new PlatformNotSupportedException();

        try
        {
            Assert.Throws<UnauthorizedAccessException>(() =>
                File.WriteAllText(Path.Combine(storage.Keys.FullName, "denied"), "probe"));
            monitor.Refresh();
            Assert.Equal(PrivateProtectionState.Unavailable, monitor.State);
            Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(payload));
        }
        finally
        {
            if (OperatingSystem.IsWindows())
            {
                var acl = storage.Keys.GetAccessControl();
                acl.RemoveAccessRuleSpecific(deny!);
                storage.Keys.SetAccessControl(acl);
            }
            else if (OperatingSystem.IsLinux())
                File.SetUnixFileMode(storage.Keys.FullName, mode);
        }
        monitor.Refresh();
        Assert.Equal("cached", protector.Unprotect(payload));
    }

    [Fact]
    public void CorruptColdStartLogsOnlyTheTransitionAndNeverRepairsTheKey()
    {
        var storage = Storage();
        EditorialDataProtection.Initialize(storage);
        var xml = storage.Keys.GetFiles().Single().FullName;
        File.WriteAllText(xml, "<key>synthetic-private-value");
        var log = new DiagnosticLog();
        using var monitor = new KeyRingAvailability(storage, TimeProvider.System, log);
        monitor.Refresh();
        monitor.Refresh();
        Assert.Equal(PrivateProtectionState.Blocked, monitor.State);
        Assert.Equal("Protección privada denegada. Estado Blocked.", Assert.Single(log.Messages));
        Assert.Equal("<key>synthetic-private-value", File.ReadAllText(xml));
        Assert.Single(storage.Keys.GetFiles());
    }
}
