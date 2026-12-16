using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BakedWithLove.Api.Data;

/// <summary>La ruta es local y estable entre despliegues. Resolver el contexto no abre la base.</summary>
public static class SqliteStorage
{
    private const int TimeoutSeconds = 5;

    internal static string ResolvePath(string? path)
    {
        path ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BakedWithLove", "bakedwithlove.db");
        if (!Path.IsPathFullyQualified(path))
            throw new ArgumentException("Storage:DatabasePath debe ser una ruta absoluta.", nameof(path));

        return path;
    }

    public static void Configure(DbContextOptionsBuilder options, string? path)
    {
        var settings = new SqliteConnectionStringBuilder
        {
            DataSource = ResolvePath(path),
            ForeignKeys = true,
            DefaultTimeout = TimeoutSeconds,
            Cache = SqliteCacheMode.Private,
            Pooling = false
        };
        options.UseSqlite(settings.ToString(), sqlite => sqlite.CommandTimeout(TimeoutSeconds))
            .AddInterceptors(new ConnectionSettings());
    }

    private sealed class ConnectionSettings : DbConnectionInterceptor
    {
        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) =>
            Apply(connection);

        public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Apply(connection);
            return Task.CompletedTask;
        }

        private static void Apply(DbConnection connection)
        {
            // EF comprueba la existencia del archivo en modo de solo lectura antes de migrarlo.
            if (new SqliteConnectionStringBuilder(connection.ConnectionString).Mode == SqliteOpenMode.ReadOnly)
                return;

            using var command = connection.CreateCommand();
            // WAL persiste en el archivo. FULL y las claves foráneas se comprueban en cada conexión.
            command.CommandText = "PRAGMA journal_mode;";
            if (command.ExecuteScalar() as string != "wal")
            {
                command.CommandText = "PRAGMA journal_mode=WAL;";
                if (command.ExecuteScalar() as string != "wal")
                    throw new InvalidOperationException("SQLite no pudo activar WAL.");
            }

            command.CommandText = "PRAGMA synchronous=FULL;";
            command.ExecuteNonQuery();
            command.CommandText = "SELECT foreign_keys, synchronous FROM pragma_foreign_keys, pragma_synchronous;";
            using var reader = command.ExecuteReader();
            if (!reader.Read() || reader.GetInt32(0) != 1 || reader.GetInt32(1) != 2 ||
                command.CommandTimeout != TimeoutSeconds)
                throw new InvalidOperationException("Configuración de SQLite incompatible.");
        }
    }
}
