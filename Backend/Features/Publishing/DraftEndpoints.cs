using System.Text.Json;
using System.Text.Json.Serialization;
using BakedWithLove.Api.Features.Authentication;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Features.Scheduling;

namespace BakedWithLove.Api.Features.Publishing;

internal static partial class DraftEndpoints
{
    private sealed record Create(Guid OperationId, JsonElement SourceRevisionId = default);
    private sealed record Discard(Guid OperationId, Guid DraftId, long DraftVersion);
    private sealed record Publish(Guid OperationId, Guid DraftId, long DraftVersion, Guid? BaseRevisionId);

    private static readonly JsonSerializerOptions Input = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    internal static void MapDraftLifecycle(this WebApplication app)
    {
        var draft = app.MapGroup("/api/admin/draft").RequireAuthorization(EditorialIdentity.Edit);
        draft.MapGet("", (HttpContext http, OperationJournal journal) => journal.ReadDraftAsync(http));
        draft.MapGet("/preview", (HttpContext http, OperationJournal journal) => journal.ReadDraftAsync(http, preview: true));
        draft.MapPost("", (HttpContext http, OperationJournal journal) => WriteAsync(http, journal, false));
        draft.MapPost("/discard", (HttpContext http, OperationJournal journal) => WriteAsync(http, journal, true));
        draft.MapPost("/products", (HttpContext http, OperationJournal journal) => EditProduct(http, journal, null));
        draft.MapPut("/products/{id}", (HttpContext http, OperationJournal journal, string id) => EditProduct(http, journal, id));
        draft.MapPatch("/products/{id}/visibility", EditVisibility);
        draft.MapPut("/schedule", EditSchedule);
        app.MapGet("/api/admin/publications", (HttpContext http, OperationJournal journal) =>
            journal.ReadPublicationsAsync(http)).RequireAuthorization(EditorialIdentity.Publish);
        app.MapPost("/api/admin/publications", PublishAsync).RequireAuthorization(EditorialIdentity.Publish);
    }

    private static async Task<IResult> PublishAsync(HttpContext http, OperationJournal journal)
    {
        static IResult Invalid() => OperationJournal.Error(400, "invalid_request");
        if (!http.Request.HasJsonContentType()) return Invalid();

        Publish? body;
        try
        {
            body = await http.Request.ReadFromJsonAsync<Publish>(Input, http.RequestAborted);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            return Invalid();
        }

        if (body == null || body.OperationId == Guid.Empty || body.DraftId == Guid.Empty ||
            body.DraftVersion < 0 || body.BaseRevisionId == Guid.Empty)
            return Invalid();

        return await journal.PublishAsync(http, body.OperationId, body.DraftId, body.DraftVersion, body.BaseRevisionId);
    }

    private static async Task<IResult> WriteAsync(HttpContext http, OperationJournal journal, bool discard)
    {
        static IResult Invalid() => OperationJournal.Error(400, "invalid_request");
        if (!http.Request.HasJsonContentType()) return Invalid();

        OperationRequest command;
        try
        {
            if (discard)
            {
                var body = await http.Request.ReadFromJsonAsync<Discard>(Input, http.RequestAborted);
                if (body == null || body.OperationId == Guid.Empty || body.DraftId == Guid.Empty || body.DraftVersion < 0)
                    return Invalid();
                command = new(body.OperationId, "draft.discard", "draft",
                    JsonSerializer.SerializeToElement(new { body.DraftId, body.DraftVersion }, Input));
            }
            else
            {
                var body = await http.Request.ReadFromJsonAsync<Create>(Input, http.RequestAborted);
                if (body == null || body.OperationId == Guid.Empty) return Invalid();
                if (body.SourceRevisionId.ValueKind == JsonValueKind.Undefined)
                    command = new(body.OperationId, "draft.create", "draft", JsonSerializer.SerializeToElement(new { }));
                else
                {
                    if (body.SourceRevisionId.ValueKind != JsonValueKind.String ||
                        !body.SourceRevisionId.TryGetGuid(out var sourceRevisionId) || sourceRevisionId == Guid.Empty)
                        return Invalid();
                    command = new(body.OperationId, "draft.restore", "draft", JsonSerializer.SerializeToElement(new { sourceRevisionId }));
                    if (!OperationRequest.Allows(http.User, command.Kind))
                        return OperationJournal.Error(403, "forbidden");
                }
            }
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            return Invalid();
        }

        return await journal.ExecuteAsync(http, command, snapshot => discard
            ? new DraftDecision.Discard()
            : new DraftDecision.Create(snapshot == null ? BusinessSchedule.Regular() : null));
    }
}
