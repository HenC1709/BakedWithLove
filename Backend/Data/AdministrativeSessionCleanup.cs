using Microsoft.Data.Sqlite;

namespace BakedWithLove.Api.Data;

internal sealed class AdministrativeSessionCleanup(
    IConfiguration configuration, ILogger<AdministrativeSessionCleanup> logger, TimeProvider? timeProvider = null) : BackgroundService
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    private const int BatchSize = 100;
    private const int MaxBatches = 10;
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await SweepAsync(clock.GetUtcNow(), stoppingToken);
            await Task.Delay(TimeSpan.FromDays(1), clock, stoppingToken);
        }
    }

    internal async Task<int> SweepAsync(DateTimeOffset now, CancellationToken cancellation)
    {
        var deleted = 0;
        var started = clock.GetTimestamp();
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var path = SqliteStorage.ResolvePath(configuration["Storage:DatabasePath"]);
            if (!File.Exists(path))
                return 0;

            using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = path,
                Mode = SqliteOpenMode.ReadWrite,
                Cache = SqliteCacheMode.Private,
                ForeignKeys = true,
                Pooling = false,
                DefaultTimeout = 1
            }.ToString());
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA journal_mode";
            if (command.ExecuteScalar() as string != "wal")
            {
                logger.LogWarning("Limpieza de sesiones aplazada por configuración incompatible.");
                return 0;
            }
            command.CommandText = "PRAGMA synchronous=FULL";
            command.ExecuteNonQuery();

            // Cada DELETE confirma su propia transacción. El corte permanece fijo durante la pasada.
            command.CommandText = """
                DELETE FROM AdministrativeSessions WHERE rowid IN (
                    SELECT rowid FROM AdministrativeSessions INDEXED BY IX_AdministrativeSessions_ExpiresAtUtc
                    WHERE ExpiresAtUtc <= $cutoff ORDER BY ExpiresAtUtc LIMIT $size
                )
                """;
            command.Parameters.AddWithValue("$cutoff", now.ToUnixTimeSeconds());
            command.Parameters.AddWithValue("$size", BatchSize);
            for (var batch = 0; batch < MaxBatches && clock.GetElapsedTime(started) < Budget; batch++)
            {
                cancellation.ThrowIfCancellationRequested();
                var count = command.ExecuteNonQuery();
                deleted += count;
                if (count < BatchSize || batch + 1 == MaxBatches)
                    break;
                await Task.Delay(TimeSpan.FromMilliseconds(50), cancellation);
            }
        }
        catch (SqliteException error) when (error.SqliteErrorCode is 5 or 6)
        {
            logger.LogWarning("Limpieza de sesiones aplazada por contención de SQLite.");
        }
        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException)
        {
            logger.LogWarning("Limpieza de sesiones aplazada por almacenamiento no disponible.");
        }
        return deleted;
    }
}
