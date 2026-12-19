using System.Net;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Data;

public static class StorageReadiness
{
    private sealed record RequiredSchema(string[] Migrations, HashSet<(string Table, string Column)> Columns);

    private static readonly Lazy<RequiredSchema> Expected = new(() =>
    {
        var options = new DbContextOptionsBuilder<BakedWithLoveDbContext>().UseSqlite().Options;
        using var db = new BakedWithLoveDbContext(options);
        var migrations = db.Database.GetMigrations().Order(StringComparer.Ordinal).ToArray();
        var columns = db.Model.GetRelationalModel().Tables
            .SelectMany(table => table.Columns.Select(column => (table.Name, column.Name)))
            .ToHashSet();
        columns.Add(("__EFMigrationsHistory", "MigrationId"));
        columns.Add(("__EFMigrationsHistory", "ProductVersion"));
        return new RequiredSchema(migrations, columns);
    });

    public static void MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
        app.MapGet("/api/ready", Check);
    }

    public static async Task<IResult> Check(HttpContext context, IConfiguration configuration)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (context.Connection.RemoteIpAddress is not { } address || !IPAddress.IsLoopback(address))
            return Results.NotFound();

        try
        {
            var path = SqliteStorage.ResolvePath(configuration["Storage:DatabasePath"]);
            var photos = configuration["Storage:PhotosPath"];
            var cancelled = context.RequestAborted;
            var probe = Task.Run(() => CanReadDatabase(path) && CanUsePhotos(photos), cancelled);
            if (await probe.WaitAsync(TimeSpan.FromSeconds(2), cancelled))
                return Results.Ok(new { status = "ready" });
        }
        catch (Exception error) when (error is SqliteException or IOException or
            UnauthorizedAccessException or ArgumentException or NotSupportedException or TimeoutException)
        {
            // La respuesta de la sonda no debe revelar rutas ni detalles del proveedor.
        }

        return Results.Json(new { status = "unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    private static bool CanReadDatabase(string path)
    {
        if (!File.Exists(path))
            return false;

        var expected = Expected.Value;
        if (expected.Migrations.Length == 0)
            return false;

        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
            DefaultTimeout = 1
        }.ToString());
        connection.Open();
        using var snapshot = connection.BeginTransaction(deferred: true);
        return HasRequiredSchema(connection, snapshot);
    }

    internal static bool HasRequiredSchema(SqliteConnection connection, SqliteTransaction snapshot)
    {
        var expected = Expected.Value;
        using var command = connection.CreateCommand();
        command.Transaction = snapshot;
        command.CommandText = "SELECT MigrationId FROM main.__EFMigrationsHistory ORDER BY MigrationId COLLATE BINARY";
        using (var reader = command.ExecuteReader())
        {
            foreach (var id in expected.Migrations)
                if (!reader.Read() || reader.GetValue(0) is not string applied || applied != id)
                    return false;
            if (reader.Read())
                return false;
        }

        command.CommandText = """
            SELECT t.name, c.name
            FROM main.sqlite_schema AS t JOIN pragma_table_xinfo(t.name, 'main') AS c
            WHERE t.type = 'table'
            """;
        var missing = new HashSet<(string, string)>(expected.Columns);
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                missing.Remove((reader.GetString(0), reader.GetString(1)));
        }
        if (missing.Count != 0)
            return false;

        command.CommandText = """
            SELECT Id, Sequence FROM main.SiteState LIMIT 2
            """;
        using var state = command.ExecuteReader();
        return state.Read() && state.GetValue(0) is 1L &&
            state.GetValue(1) is long sequence && sequence >= 0 && !state.Read();
    }

    private static bool CanUsePhotos(string? root)
    {
        if (root is null)
            return true;
        if (!Path.IsPathFullyQualified(root))
            return false;

        foreach (var folder in new[] { "normalized", "thumbnails", "full", "temporary" })
        {
            var path = Path.Combine(root, folder, Path.GetRandomFileName());
            using var probe = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite,
                FileShare.None, 1, FileOptions.DeleteOnClose);
            probe.WriteByte(1);
            probe.Position = 0;
            if (probe.ReadByte() != 1)
                return false;
        }
        return true;
    }
}
