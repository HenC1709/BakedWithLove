using BakedWithLove.Api.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Primitives;

namespace BakedWithLove.Api.Features.Catalog;

internal static class PublicMenuEndpoints
{
    internal static void MapPublicMenu(this WebApplication app) =>
        app.MapGet("/api/menu", GetMenu).AllowAnonymous();

    internal static bool TrySlot(StringValues values, out TimeSlot? slot)
    {
        slot = values.Count == 1 ? values[0] switch
        {
            "morning" => TimeSlot.Morning,
            "midday" => TimeSlot.Midday,
            "afternoon" => TimeSlot.Afternoon,
            _ => null
        } : null;
        return values.Count == 0 || slot.HasValue;
    }

    private static async Task<IResult> GetMenu(HttpContext context,
        TimeProvider clock, CancellationToken cancellation)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (!TrySlot(context.Request.Query["slot"], out var slot))
            return Problem(400, "invalid_request");

        try
        {
            // La resolución del contexto también valida la ruta configurada.
            var db = context.RequestServices.GetRequiredService<BakedWithLoveDbContext>();
            return Results.Ok(await db.ReadPublicMenuAsync(slot, clock, cancellation));
        }
        catch (Exception error) when (error is SqliteException or IOException or UnauthorizedAccessException
            or InvalidOperationException or ArgumentException or FormatException or OverflowException
            or TimeoutException or InvalidCastException or TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return Problem(503, "publication_unavailable");
        }
    }

    private static IResult Problem(int status, string code) =>
        Results.Problem(statusCode: status, extensions: new Dictionary<string, object?> { ["code"] = code });
}
