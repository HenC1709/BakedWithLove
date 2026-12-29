using BakedWithLove.Api.Data;
using Microsoft.Data.Sqlite;

namespace BakedWithLove.Api.Features.Operations;

internal sealed class OperationCleanup(IConfiguration configuration, TimeProvider clock,
    ILogger<OperationCleanup> logger) : BackgroundService
{
    internal const int BatchSize = 100;
    internal static readonly TimeSpan Budget = TimeSpan.FromSeconds(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var count = await SweepAsync(stoppingToken);
            // Si queda trabajo, ceder el escritor entre lotes. En caso normal basta una pasada diaria.
            var delay = count == BatchSize ? TimeSpan.FromMinutes(5) : TimeSpan.FromDays(1);
            await Task.Delay(delay, clock, stoppingToken);
        }
    }

    internal async Task<int> SweepAsync(CancellationToken token)
    {
        try
        {
            var started = clock.GetTimestamp();
            var path = SqliteStorage.ResolvePath(configuration["Storage:DatabasePath"]);
            if (!File.Exists(path)) return 0;
            await using var connection = new SqliteConnection(
                ProvisioningDatabase.ConnectionString(path, SqliteOpenMode.ReadWrite));
            await connection.OpenAsync(token);
            await using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA journal_mode";
            if (await command.ExecuteScalarAsync(token) as string != "wal")
            {
                logger.LogWarning("Retirada de resultados aplazada por configuración incompatible.");
                return 0;
            }
            command.CommandText = "PRAGMA synchronous=FULL";
            await command.ExecuteNonQueryAsync(token);

            // Reservar margen para la espera de SQLite (un segundo). Si se agota el presupuesto,
            // disponer la transacción sin confirmar conserva íntegramente el lote.
            if (clock.GetElapsedTime(started) >= Budget - TimeSpan.FromSeconds(1)) return 0;
            await using var transaction = connection.BeginTransaction(deferred: false);
            command.Transaction = transaction;
            if (clock.GetElapsedTime(started) >= Budget) return 0;
            command.CommandText = """
                UPDATE Operations SET Kind=NULL, NormalizationVersion=NULL, Fingerprint=NULL,
                    StatusCode=NULL, ResultJson=NULL, ConfirmedAtUtc=NULL, ClearedAtUtc=$now
                WHERE rowid IN (
                    SELECT rowid FROM Operations INDEXED BY IX_Operations_ExpiresAtUtc
                    WHERE ClearedAtUtc IS NULL AND ExpiresAtUtc <= $now ORDER BY ExpiresAtUtc LIMIT $size
                )
                """;
            command.Parameters.AddWithValue("$now", clock.GetUtcNow().ToUnixTimeSeconds());
            command.Parameters.AddWithValue("$size", BatchSize);
            var count = await command.ExecuteNonQueryAsync(token);
            if (clock.GetElapsedTime(started) >= Budget)
            {
                logger.LogWarning("Retirada de resultados revertida por límite de duración.");
                return 0;
            }
            await transaction.CommitAsync(token);
            if (count > 0) logger.LogInformation("Resultados de operaciones retirados: {Count}", count);
            return count;
        }
        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException)
        {
            logger.LogWarning("Retirada de resultados aplazada por almacenamiento no disponible.");
            return 0;
        }
    }
}
