using System.Net;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Features.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BakedWithLove.Api.Tests.Data;

public sealed partial class StorageReadinessTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bwl-ready-");
    private string DatabasePath => Path.Combine(directory.FullName, "catalog.db");

    private BakedWithLoveDbContext Open()
    {
        var builder = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(builder, DatabasePath);
        return new BakedWithLoveDbContext(builder.Options);
    }

    private void Migrate(string? target = null)
    {
        using var db = Open();
        db.Database.Migrate(target);
    }

    private async Task<int> Probe(string? photos = null, string? path = null, string ip = "127.0.0.1")
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        var config = new ConfigurationManager
        {
            ["Storage:DatabasePath"] = path ?? DatabasePath,
            ["Storage:PhotosPath"] = photos
        };
        var result = await StorageReadiness.Check(context, config);
        return Assert.IsAssignableFrom<IStatusCodeHttpResult>(result).StatusCode!.Value;
    }

    private async Task<WebApplication> StartServer(string? photos = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["Storage:DatabasePath"] = DatabasePath;
        builder.Configuration["Storage:PhotosPath"] = photos;
        builder.Services.AddEditorialDataProtection(null);
        var app = builder.Build();
        app.MapHealthEndpoints();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        return app;
    }

    private static async Task Check(HttpClient client, bool ready)
    {
        using var health = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("{\"status\":\"ok\"}", await health.Content.ReadAsStringAsync());
        using var response = await client.GetAsync("/api/ready");
        Assert.Equal(ready ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var status = ready ? "ready" : "unavailable";
        Assert.Equal("{\"status\":\"" + status + "\"}", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task HttpProbeRecoversAfterMigrationAndDetectsMissingTable()
    {
        await using var app = await StartServer();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await Check(client, false);
        Assert.False(File.Exists(DatabasePath));
        File.WriteAllBytes(DatabasePath, []);
        await Check(client, false);
        Assert.Equal(0, new FileInfo(DatabasePath).Length);
        Migrate(CatalogSchema.Initial);
        await Check(client, false);
        using (var old = Open())
            Assert.Equal(CatalogSchema.Initial, Assert.Single(old.Database.GetAppliedMigrations()));
        Migrate(CatalogSchema.Identity);
        await Check(client, false);
        Migrate(CatalogSchema.Sessions);
        await Check(client, false);
        Migrate();
        await Check(client, true);
        using var alias = await client.GetAsync("/api/health/ready");
        Assert.Equal(HttpStatusCode.NotFound, alias.StatusCode);
        using var db = Open();
        Assert.Empty(db.Users);
        db.Database.ExecuteSqlRaw("DROP TABLE ProductSlots");
        await Check(client, false);
    }

    [Theory]
    [InlineData("DROP TABLE StockChanges")]
    [InlineData("ALTER TABLE Operations RENAME COLUMN ClearedAtUtc TO Missing")]
    [InlineData("ALTER TABLE StockBatches RENAME COLUMN Sequence TO Missing")]
    [InlineData("DROP TABLE __EFMigrationsHistory")]
    [InlineData("DELETE FROM __EFMigrationsHistory WHERE MigrationId=(SELECT min(MigrationId) FROM __EFMigrationsHistory)")]
    [InlineData("UPDATE __EFMigrationsHistory SET MigrationId='00000000000000_Unknown' WHERE MigrationId=(SELECT min(MigrationId) FROM __EFMigrationsHistory)")]
    [InlineData("INSERT INTO __EFMigrationsHistory VALUES ('99991231235959_Future','10.0.16')")]
    [InlineData("DROP TABLE AspNetUserClaims")]
    [InlineData("DROP TABLE AspNetUserLogins")]
    [InlineData("DROP TABLE AspNetUserTokens")]
    [InlineData("DROP TABLE AspNetUsers")]
    [InlineData("ALTER TABLE AspNetUsers RENAME COLUMN SecurityStamp TO MissingStamp")]
    [InlineData("ALTER TABLE AspNetUserClaims RENAME COLUMN ClaimValue TO MissingValue")]
    [InlineData("ALTER TABLE ProductEntries RENAME COLUMN Description TO MissingDescription")]
    [InlineData("ALTER TABLE Revisions RENAME COLUMN AuthorId TO MissingAuthor")]
    [InlineData("DROP TRIGGER guard_SiteState_DELETE; DELETE FROM SiteState")]
    [InlineData("DROP TRIGGER guard_SiteState_UPDATE; PRAGMA ignore_check_constraints=ON; UPDATE SiteState SET Sequence=-1")]
    public async Task IncompatibleSchemaOrStateOnlyDisablesReadiness(string mutation)
    {
        Migrate();
        await using var app = await StartServer();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await Check(client, true);
        using var db = Open();
        db.Database.OpenConnection();
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = mutation;
        command.ExecuteNonQuery();
        await Check(client, false);
    }

    [Theory]
    [InlineData("DROP TABLE AdministrativeSessions")]
    [InlineData("ALTER TABLE AdministrativeSessions RENAME COLUMN RevokedAtUtc TO Missing")]
    public async Task IncompleteSessionSchemaFailsReadinessOnly(string mutation)
    {
        Migrate();
        using var db = Open();
        db.Database.ExecuteSqlRaw(mutation);
        await using var app = await StartServer();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await Check(client, false);
    }

    [Fact]
    public async Task RepeatedProbesDoNotCommitWritesOrRequireAccounts()
    {
        Migrate();
        using var db = Open();
        db.Database.OpenConnection();
        using var observer = db.Database.GetDbConnection().CreateCommand();
        observer.CommandText = "PRAGMA data_version";
        var version = Assert.IsType<long>(observer.ExecuteScalar());
        await using var app = await StartServer();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Check(client, true)));
        Assert.Equal(version, observer.ExecuteScalar());
        Assert.Empty(db.Users);
        Assert.Equal(db.Database.GetMigrations(), db.Database.GetAppliedMigrations());
    }

    [Fact]
    public async Task LockedDatabaseRecoversWithoutRestartOrProbeWrites()
    {
        Migrate();
        await using var app = await StartServer();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        await Check(client, true);
        using (var blocker = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false
        }.ToString()))
        {
            blocker.Open();
            using var command = blocker.CreateCommand();
            command.CommandText = "PRAGMA locking_mode=EXCLUSIVE; BEGIN EXCLUSIVE";
            command.ExecuteNonQuery();
            await Check(client, false).WaitAsync(TimeSpan.FromSeconds(2));
        }
        await Check(client, true);
    }

    [Fact]
    public async Task HttpProbeRecoversFromCorruptionAndMissingPhotoVolume()
    {
        var photos = Path.Combine(directory.FullName, "photos");
        await using var app = await StartServer(photos);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        Migrate();
        await Check(client, false);
        foreach (var name in new[] { "normalized", "thumbnails", "full", "temporary" })
            Directory.CreateDirectory(Path.Combine(photos, name));
        await Check(client, true);
        var saved = DatabasePath + ".offline";
        File.Move(DatabasePath, saved);
        File.WriteAllText(DatabasePath, new string('x', 1024));
        await Check(client, false);
        File.Move(saved, DatabasePath, overwrite: true);
        await Check(client, true);
        Assert.Empty(Directory.EnumerateFiles(photos, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task ConfiguredVolumeRequiresEveryDirectoryAndLeavesNoProbeFiles()
    {
        Migrate();
        var root = Path.Combine(directory.FullName, "photos");
        Assert.Equal(503, await Probe(root));
        Assert.False(Directory.Exists(root));
        foreach (var name in new[] { "normalized", "thumbnails", "full", "temporary" })
        {
            Directory.CreateDirectory(Path.Combine(root, name));
        }
        Assert.Equal(200, await Probe(root));
        Directory.Delete(Path.Combine(root, "full"));
        Assert.Equal(503, await Probe(root));
        Directory.CreateDirectory(Path.Combine(root, "full"));
        Assert.Equal(200, await Probe(root));
        Assert.Empty(Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories));
        Assert.Equal(503, await Probe("relative"));
    }

    [Fact]
    public async Task RejectsRemoteClientsInvalidPathsAndCorruption()
    {
        Assert.Equal(404, await Probe(ip: "192.0.2.1"));
        Assert.Equal(503, await Probe(path: "relative.db"));
        File.WriteAllText(DatabasePath, new string('x', 1024));
        Assert.Equal(503, await Probe(ip: "::1"));
    }

    public void Dispose() => directory.Delete(recursive: true);
}
