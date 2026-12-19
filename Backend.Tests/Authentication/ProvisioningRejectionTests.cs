using System.Diagnostics;
using System.Net;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Authentication;

public sealed partial class DataProtectionTests
{
    [Theory]
    [InlineData("environment")]
    [InlineData("holder")]
    [InlineData("permissions")]
    [InlineData("short")]
    [InlineData("long")]
    [InlineData("mismatch")]
    [InlineData("escape")]
    [InlineData("exception")]
    public async Task ProvisioningRejectsUnconfirmedOrInvalidInput(string reason)
    {
        var storage = Storage();
        await using var app = Provisioner(storage);
        using var db = InitialDb();
        await db.Database.MigrateAsync();
        var password = reason switch
        {
            "short" => new string('x', 14),
            "long" => new string('x', 129),
            "escape" => "\u001b",
            _ => TestPassword
        };
        var keys = Keys(reason == "environment" ? "BakedWithLove.Production" : storage.Application,
            Holder, reason == "holder" ? "different" : Holder,
            reason == "permissions" ? "edit publish" : ExplicitPermissions,
            password, reason == "mismatch" ? NewPassword : password);
        var prompted = false;
        Assert.False(await Provision(app, storage, () =>
        {
            prompted = true;
            return reason == "exception" ? throw new IOException(TestPassword) : keys();
        }));
        Assert.True(prompted);
        Assert.Empty(db.Users);
        Assert.Empty(db.UserClaims);
    }

    [Theory]
    [InlineData("absent")]
    [InlineData("corrupt")]
    [InlineData("locked")]
    [InlineData("schema")]
    [InlineData("index")]
    [InlineData("history")]
    [InlineData("orphan")]
    [InlineData("protection")]
    public async Task ProvisioningRejectsBrokenStorageBeforePrompt(string reason)
    {
        var storage = Storage();
        await using var app = Provisioner(storage);
        using var db = InitialDb();
        if (reason == "corrupt")
            await File.WriteAllTextAsync(InitialPath, new string('x', 2048));
        else if (reason != "absent")
            await db.Database.MigrateAsync();
        switch (reason)
        {
            case "schema":
                await db.Database.ExecuteSqlRawAsync("DROP TABLE AdministrativeSessions");
                break;
            case "index":
                await db.Database.ExecuteSqlRawAsync("DROP INDEX UserNameIndex");
                break;
            case "history":
                await db.Database.ExecuteSqlRawAsync("UPDATE __EFMigrationsHistory SET MigrationId=MigrationId || 'x'");
                break;
            case "orphan":
                await db.Database.ExecuteSqlRawAsync("""
                    PRAGMA foreign_keys=OFF;
                    INSERT INTO Revisions(Id,AuthorId,CreatedAtUtc,DraftVersion,MiddayStarts,AfternoonStarts)
                    VALUES ('historical','unchanged','2025-01-01',1,690,900);
                    PRAGMA foreign_keys=ON;
                    """);
                break;
            case "protection":
                File.Delete(storage.Marker);
                break;
        }
        var prompted = false;
        using (reason == "locked" ? File.Open(InitialPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None) : null)
            Assert.False(await Provision(app, storage, () => { prompted = true; return default; }));
        Assert.False(prompted);
        if (reason == "absent")
            Assert.False(File.Exists(InitialPath));
        else if (reason == "corrupt")
            Assert.Equal(new string('x', 2048), await File.ReadAllTextAsync(InitialPath));
        else
        {
            Assert.Empty(db.Users);
            Assert.Empty(db.UserClaims);
            if (reason == "orphan")
                Assert.Equal("unchanged", await db.Database.SqlQueryRaw<string>("SELECT AuthorId AS Value FROM Revisions").SingleAsync());
        }
    }

    [Fact]
    public async Task ProvisioningRefusesHistoricalCatalogWithoutChangingAuthors()
    {
        var storage = Storage();
        await using var app = Provisioner(storage);
        using var db = InitialDb();
        await db.Database.MigrateAsync(Data.CatalogSchema.Initial);
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Revisions(Id,AuthorId,CreatedAtUtc,DraftVersion,MiddayStarts,AfternoonStarts)
            VALUES ('historical','previous-author','2025-01-01',1,690,900);
            """);
        Assert.False(await Provision(app, storage, CorrectInput()));
        Assert.Equal("previous-author", await db.Database.SqlQueryRaw<string>("SELECT AuthorId AS Value FROM Revisions").SingleAsync());
        Assert.Equal(Data.CatalogSchema.Initial, Assert.Single(db.Database.GetAppliedMigrations()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProvisioningRejectsRedirectedProcessAndExtraArguments(bool extra)
    {
        var storage = Storage();
        await using var app = Provisioner(storage);
        using var db = InitialDb();
        await db.Database.MigrateAsync();
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add(typeof(ProtectionStorage).Assembly.Location);
        start.ArgumentList.Add(AdministratorProvisioning.Command);
        if (extra)
            start.ArgumentList.Add("--unexpected-option");
        start.Environment["DOTNET_ENVIRONMENT"] = "Testing";
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Testing";
        start.Environment["Storage__DatabasePath"] = InitialPath;
        start.Environment["DataProtection__KeysPath"] = root;
        start.Environment["DataProtection__TrustPath"] = storage.TrustPath;
        using var process = Process.Start(start)!;
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(1, process.ExitCode);
            Assert.Empty(await process.StandardOutput.ReadToEndAsync());
            Assert.Empty(await process.StandardError.ReadToEndAsync());
            Assert.Empty(db.Users);
        }
        finally
        {
            if (!process.HasExited)
                process.Kill();
        }
    }

    [Fact]
    public async Task ProvisioningDoesNotAutostartOrInterruptPublicApi()
    {
        var storage = Storage();
        await using var command = Provisioner(storage);
        using var db = InitialDb();
        await db.Database.MigrateAsync();
        using var certificate = LoopbackCertificate();
        await using var server = await StartAuthentication(certificate, initialize: false);
        using var client = HttpsClient(server, certificate, new CookieContainer());
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
        Assert.Empty(db.Users);
        Assert.True(await Provision(command, storage, CorrectInput()));
        Assert.Equal("{\"status\":\"ready\"}", await client.GetStringAsync("/api/ready"));
        using var result = await Submit(client, await RequestToken(client), name: Holder);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
    }
}
