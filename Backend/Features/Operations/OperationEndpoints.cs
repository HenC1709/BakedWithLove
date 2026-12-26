using System.Text.Json;
using System.Text.Json.Serialization;
using BakedWithLove.Api.Features.Authentication;

namespace BakedWithLove.Api.Features.Operations;

internal static class OperationEndpoints
{
    private static readonly JsonSerializerOptions BatchInput = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static void MapAvailability(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin/availability").RequireAuthorization(EditorialIdentity.Availability);
        group.MapGet("", (HttpContext http, OperationJournal journal) => journal.ReadAvailabilityAsync(http));
        group.MapPost("/batches", CreateBatch);
    }

    private static async Task<IResult> CreateBatch(HttpContext http, OperationJournal journal)
    {
        static IResult Invalid() => OperationJournal.Error(400, "invalid_request");
        if (!http.Request.HasJsonContentType()) return Invalid();
        AvailabilityBatchInput? body;
        try
        {
            body = await http.Request.ReadFromJsonAsync<AvailabilityBatchInput>(BatchInput, http.RequestAborted);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            return Invalid();
        }
        return body == null ? Invalid() : await journal.CreateBatchAsync(http, body);
    }

    internal static void MapOperationRecovery(this WebApplication app)
    {
        app.MapGet("/api/admin/operations/{id}", async (HttpContext http, string id, OperationJournal journal) =>
        {
            if (!Guid.TryParseExact(id, "D", out var operationId))
                return OperationJournal.Error(400, "invalid_request");
            return await journal.RecoverAsync(http, operationId);
        }).RequireAuthorization();
    }
}
