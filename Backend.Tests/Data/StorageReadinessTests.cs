using System.Net;
using BakedWithLove.Api.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BakedWithLove.Api.Tests.Data;

public sealed class StorageReadinessTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bwl-ready-");
    private string DatabasePath => Path.Combine(directory.FullName, "catalog.db");

    private void Migrate()
    {
        var builder = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(builder, DatabasePath);
        using var db = new BakedWithLoveDbContext(builder.Options);
        db.Database.Migrate();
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

    [Fact]
    public async Task HttpProbeRecoversAfterMigrationAndDetectsMissingTable()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["Storage:DatabasePath"] = DatabasePath;
        builder.Configuration["Storage:PhotosPath"] = null;
        await using var app = builder.Build();
        app.MapHealthEndpoints();
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        async Task Check(HttpStatusCode expected, string status)
        {
            Assert.Equal("{\"status\":\"ok\"}", await client.GetStringAsync("/api/health"));
            using var response = await client.GetAsync("/api/ready");
            Assert.Equal(expected, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            Assert.Equal("{\"status\":\"" + status + "\"}", await response.Content.ReadAsStringAsync());
        }

        await Check(HttpStatusCode.ServiceUnavailable, "unavailable");
        Assert.False(File.Exists(DatabasePath));
        File.WriteAllBytes(DatabasePath, []);
        await Check(HttpStatusCode.ServiceUnavailable, "unavailable");
        Migrate();
        await Check(HttpStatusCode.OK, "ready");
        using var alias = await client.GetAsync("/api/health/ready");
        Assert.Equal(HttpStatusCode.NotFound, alias.StatusCode);
        var options = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(options, DatabasePath);
        using var db = new BakedWithLoveDbContext(options.Options);
        db.Database.ExecuteSqlRaw("DROP TABLE ProductSlots");
        await Check(HttpStatusCode.ServiceUnavailable, "unavailable");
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
