using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Publishing;
using Microsoft.EntityFrameworkCore;
using Stock = BakedWithLove.Api.Features.Availability.Availability;
using static BakedWithLove.Api.Features.Operations.OperationJournal;

namespace BakedWithLove.Api.Features.Operations;

internal static class OperationVersions
{
    // Leer las precondiciones del mismo contenido que se usó para calcular la huella.
    internal static async Task<IResult?> CheckAsync(BakedWithLoveDbContext db, SiteState state,
        OperationRequest request, CancellationToken token)
    {
        var body = request.Content;
        if (request.Kind == "photo.create") return null;
        if (request.Kind is "draft.create" or "draft.restore")
            return state.DraftRevisionId == null ? null : Error(409, "draft_conflict");

        if (request.Kind is "availability.batch" or "availability.undo")
        {
            if (!Id(body, "revisionId", out var revision)) return Error(400, "invalid_request");
            if (revision != state.PublishedRevisionId) return Error(409, "revision_conflict");
            return await CheckStockAsync(db, revision, request, token);
        }

        if (!Id(body, "draftId", out var draftId) || !Version(body, "draftVersion", out var expected))
            return Error(400, "invalid_request");
        if (draftId != state.DraftRevisionId) return Error(409, "draft_conflict");
        var draft = await db.Set<Revision>().SingleOrDefaultAsync(r => r.Id == draftId, token);
        if (draft == null || draft.PublishedAtUtc != null || draft.DraftVersion != expected)
            return Error(409, "draft_conflict");
        if (request.Kind != "publication.create") return null;

        if (!body.TryGetProperty("baseRevisionId", out var value)) return Error(400, "invalid_request");
        Guid? reviewed = null;
        if (value.ValueKind != JsonValueKind.Null)
        {
            if (!Id(body, "baseRevisionId", out var id)) return Error(400, "invalid_request");
            reviewed = id;
        }
        return reviewed == draft.BaseRevisionId && reviewed == state.PublishedRevisionId
            ? null : Error(409, "revision_conflict");
    }

    private static async Task<IResult?> CheckStockAsync(BakedWithLoveDbContext db, Guid revision,
        OperationRequest request, CancellationToken token)
    {
        Dictionary<Guid, long> expected = [];
        if (request.Kind == "availability.undo")
        {
            if (!Guid.TryParseExact(request.Resource, "D", out var batch)) return Error(400, "invalid_request");
            var original = await db.Set<StockBatch>().AsNoTracking().SingleOrDefaultAsync(b => b.Id == batch, token);
            if (original == null) return Error(404, "not_found");
            if (original.RevisionId != revision) return Error(409, "revision_conflict");
            expected = await db.Set<StockChange>().Where(c => c.BatchId == batch)
                .ToDictionaryAsync(c => c.ProductId, c => c.ResultingVersion, token);
        }
        else
        {
            if (!request.Content.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return Error(400, "invalid_request");
            foreach (var item in items.EnumerateArray())
            {
                if (!Id(item, "productId", out var product) || !Version(item, "stockVersion", out var version))
                    return Error(400, "invalid_request");
                if (!expected.TryAdd(product, version)) return Error(422, "invalid_batch");
            }
        }
        return await CheckExpectedAsync(db, revision, expected, token);
    }

    internal static async Task<IResult?> CheckExpectedAsync(BakedWithLoveDbContext db, Guid revision,
        Dictionary<Guid, long> expected, CancellationToken token)
    {
        if (expected.Count == 0) return Error(422, "invalid_batch");

        var ids = expected.Keys.ToArray();
        var current = await (from entry in db.Set<ProductEntryRow>()
                             join stock in db.Set<Stock>() on entry.ProductId equals stock.ProductId
                             where entry.RevisionId == revision && entry.Visibility == Visibility.Included
                                 && ids.Contains(entry.ProductId)
                             select new { entry.ProductId, stock.StockVersion })
            .ToDictionaryAsync(p => p.ProductId, p => p.StockVersion, token);
        var conflicts = ids.Where(id => !current.TryGetValue(id, out var actual) || actual != expected[id]).ToArray();
        return conflicts.Length == 0 ? null : Results.Problem(statusCode: 409,
            extensions: new Dictionary<string, object?> { ["code"] = "stock_conflict", ["conflictingProductIds"] = conflicts });
    }

    internal static bool HasDuplicateProducts(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("items", out var items)
            || items.ValueKind != JsonValueKind.Array) return false;
        var ids = new HashSet<Guid>();
        return items.EnumerateArray().Any(item => Id(item, "productId", out var product) && !ids.Add(product));
    }

    internal static IResult Conflict(string kind) => Error(409, kind switch
    {
        "availability.batch" or "availability.undo" => "stock_conflict",
        "publication.create" => "revision_conflict",
        _ => "draft_conflict"
    });

    internal static bool Id(JsonElement value, string name, out Guid id)
    {
        id = default;
        return value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var field)
            && field.ValueKind == JsonValueKind.String && field.TryGetGuid(out id) && id != Guid.Empty;
    }

    private static bool Version(JsonElement value, string name, out long version)
    {
        version = default;
        return value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.Number
            && field.TryGetInt64(out version) && version >= 0;
    }
}
