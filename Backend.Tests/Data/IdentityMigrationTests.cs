using System.Data.Common;
using System.Text.Json;
using BakedWithLove.Api.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BakedWithLove.Api.Tests.Data;

public sealed partial class IdentityMigrationTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bwl-b3-");
    private readonly MigrationHook hook = new();
    private BakedWithLoveDbContext db;
    private SqliteConnection Connection => (SqliteConnection)db.Database.GetDbConnection();

    public IdentityMigrationTests() => db = Open();

    private BakedWithLoveDbContext Open()
    {
        var options = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(options, Path.Combine(directory.FullName, "catalog.db"));
        options.AddInterceptors(hook);
        var context = new BakedWithLoveDbContext(options.Options);
        context.Database.OpenConnection();
        return context;
    }

    private void Reopen()
    {
        db.Dispose();
        db = Open();
    }

    public void Dispose()
    {
        db.Dispose();
        directory.Delete(recursive: true);
    }

    private void Run(string sql)
    {
        using var command = Connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private object? Scalar(string sql)
    {
        using var command = Connection.CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private string[] Rows(string sql)
    {
        using var command = Connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<string>();
        while (reader.Read())
        {
            var values = new object[reader.FieldCount];
            reader.GetValues(values);
            rows.Add(JsonSerializer.Serialize(values));
        }
        return rows.Order(StringComparer.Ordinal).ToArray();
    }

    private static readonly string[] Catalog = ["SiteState", "Revisions", "Products", "ProductEntries",
        "Slots", "ProductSlots", "WeeklyDays", "SpecialDays", "Availabilities", "Photos"];

    private string[] Contents(params string[] tables) =>
        tables.SelectMany(table => Rows($"SELECT * FROM main.{table}").Select(row => table + row)).ToArray();

    private const string AuthorGate = "INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (unknown_author)";

    private sealed class MigrationHook : DbCommandInterceptor
    {
        public Action<string>? Before { get; set; }

        public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData,
            InterceptionResult<int> result)
        {
            Before?.Invoke(command.CommandText);
            return result;
        }
    }

    private void Apply(bool script, bool up, bool reconcile = false, string? marker = null, Action? inject = null)
    {
        var target = up ? CatalogSchema.Identity : CatalogSchema.Initial;
        var steps = new List<(string Marker, Action Callback)>();
        if (reconcile) steps.Add((AuthorGate, ImportVerifiedAuthors));
        if (marker != null) steps.Add((marker, inject ?? throw new ArgumentNullException(nameof(inject))));

        if (!script)
        {
            hook.Before = sql =>
            {
                if (steps.Count == 0 || !sql.TrimStart().StartsWith(steps[0].Marker, StringComparison.Ordinal)) return;
                var callback = steps[0].Callback;
                steps.RemoveAt(0);
                callback();
            };
            try { db.Database.Migrate(target); }
            finally { hook.Before = null; }
        }
        else
        {
            var file = $"AddAdministrativeIdentity.{(up ? "Up" : "Down")}.sql";
            var sql = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "T07-B2", file));
            try
            {
                while (steps.Count > 0)
                {
                    var (boundary, callback) = steps[0];
                    var index = sql.IndexOf(boundary, StringComparison.Ordinal);
                    Assert.True(index > 0, boundary);
                    Run(sql[..index]);
                    callback();
                    sql = sql[index..];
                    steps.RemoveAt(0);
                }
                Run(sql);
            }
            catch (InjectedFailure)
            {
                Run("ROLLBACK");
                throw;
            }
        }
        Assert.Empty(steps);
    }

    private sealed class InjectedFailure(string marker) : Exception(marker);

    [Fact]
    public void FreshInstallRunsAllMigrations()
    {
        db.Database.Migrate();
        Verify(true, sessions: true, commercial: true);
        Assert.True(ProvisioningDatabase.Preflight(db, Connection.DataSource));
        Assert.Equal(0L, Scalar("SELECT count(*) FROM AdministrativeSessions"));
        Assert.Equal(0L, Scalar("SELECT count(*) FROM AspNetUsers"));
        Assert.Equal(0L, Scalar("SELECT count(*) FROM Revisions"));
        Assert.Empty(db.Database.GetPendingMigrations());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyCatalogCanUpgradeRevertAndUpgradeAgain(bool script)
    {
        db.Database.Migrate(CatalogSchema.Initial);
        foreach (var up in new[] { true, false, true })
        {
            Apply(script, up);
            Verify(up);
            Reopen();
            Verify(up);
        }
    }
}
