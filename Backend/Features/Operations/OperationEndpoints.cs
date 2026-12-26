using BakedWithLove.Api.Features.Authentication;

namespace BakedWithLove.Api.Features.Operations;

internal static class OperationEndpoints
{
    internal static void MapAvailability(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin/availability").RequireAuthorization(EditorialIdentity.Availability);
        group.MapGet("", (HttpContext http, OperationJournal journal) => journal.ReadAvailabilityAsync(http));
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
