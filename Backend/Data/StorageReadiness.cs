using System.Net;
using Microsoft.Data.Sqlite;

namespace BakedWithLove.Api.Data;

public static class StorageReadiness
{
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
            var probe = Task.Run(() => CanReadCatalog(path) && CanUsePhotos(photos), cancelled);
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

    private static bool CanReadCatalog(string path)
    {
        if (!File.Exists(path))
            return false;

        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
            DefaultTimeout = 1
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        // LIMIT 0 obliga a resolver columnas sin recorrer los productos ni sus combinaciones.
        command.CommandText = """
            SELECT p.Id, r.DraftVersion, a.StockVersion, e.PriceCop, ps.Slot, s.Code,
                   w.Weekday, d.LocalDate, f.Id
            FROM Products p, Revisions r, Availabilities a, ProductEntries e, ProductSlots ps,
                 Slots s, WeeklyDays w, SpecialDays d, Photos f LIMIT 0;
            """;
        command.ExecuteNonQuery();
        command.CommandText = """
            SELECT 1 FROM SiteState WHERE Id = 1 AND Sequence >= 0
              AND (SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId DESC LIMIT 1)
                  = '20261215013445_InitialCatalogPersistence';
            """;
        return command.ExecuteScalar() is 1L;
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
