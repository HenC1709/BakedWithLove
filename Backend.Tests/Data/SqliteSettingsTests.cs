using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Data;

public class SqliteSettingsTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bwl-settings-");

    [Fact]
    public async Task IndependentConnectionsEnforceStoragePolicy()
    {
        var path = Path.Combine(directory.FullName, "settings.db");
        var options = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(options, path);
        using var first = new BakedWithLoveDbContext(options.Options);
        await using var second = new BakedWithLoveDbContext(options.Options);
        Assert.False(File.Exists(path));
        await CheckConnections(first, second);
    }

    [Fact]
    public async Task EmptyFileMigrationPreservesPolicyOnNewConnections()
    {
        var path = Path.Combine(directory.FullName, "empty.db");
        File.WriteAllBytes(path, []);
        var options = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(options, path);
        using (var migration = new BakedWithLoveDbContext(options.Options))
            migration.Database.Migrate();

        using var first = new BakedWithLoveDbContext(options.Options);
        await using var second = new BakedWithLoveDbContext(options.Options);
        await CheckConnections(first, second);
        Assert.Empty(first.Database.GetPendingMigrations());
        Assert.Single(second.Set<SiteState>());
    }

    private static async Task CheckConnections(BakedWithLoveDbContext first, BakedWithLoveDbContext second)
    {
        first.Database.OpenConnection();
        await second.Database.OpenConnectionAsync();

        foreach (var db in new[] { first, second })
        {
            var connection = Assert.IsType<SqliteConnection>(db.Database.GetDbConnection());
            var settings = new SqliteConnectionStringBuilder(connection.ConnectionString);
            Assert.False(settings.Pooling);
            Assert.Equal(SqliteCacheMode.Private, settings.Cache);
            using var cmd = connection.CreateCommand();
            Assert.Equal(5, connection.DefaultTimeout);
            Assert.Equal(5, db.Database.GetCommandTimeout());
            Assert.Equal(5, cmd.CommandTimeout);
            cmd.CommandText = "PRAGMA foreign_keys";
            Assert.Equal(1L, cmd.ExecuteScalar());
            cmd.CommandText = "PRAGMA journal_mode";
            Assert.Equal("wal", cmd.ExecuteScalar());
            cmd.CommandText = "PRAGMA synchronous";
            Assert.Equal(2L, cmd.ExecuteScalar());
        }
    }

    [Fact]
    public void StaleTokenAndBusyWriterAreDifferentFailures()
    {
        var options = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(options, Path.Combine(directory.FullName, "conflicts.db"));
        using var first = new BakedWithLoveDbContext(options.Options);
        using var second = new BakedWithLoveDbContext(options.Options);
        first.Database.Migrate(CatalogSchema.Initial);
        first.Database.OpenConnection();
        second.Database.OpenConnection();
        var original = first.Set<SiteState>().Single();
        var stale = second.Set<SiteState>().Single();
        original.Sequence++;
        first.SaveChanges();
        stale.Sequence++;
        Assert.Throws<DbUpdateConcurrencyException>(() => second.SaveChanges());

        using var writer = first.Database.BeginTransaction();
        var error = Assert.Throws<SqliteException>(() => second.Database.BeginTransaction());
        Assert.Equal(5, error.SqliteErrorCode);
    }

    [Fact]
    public void RejectsWorkingDirectoryDependentPaths() =>
        Assert.Throws<ArgumentException>(() => SqliteStorage.Configure(new DbContextOptionsBuilder(), "local.db"));

    public void Dispose() => directory.Delete(recursive: true);
}
