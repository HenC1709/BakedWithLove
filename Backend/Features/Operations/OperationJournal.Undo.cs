using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Features.Operations;

internal sealed record AvailabilityUndoInput(Guid OperationId, Guid RevisionId);

internal sealed partial class OperationJournal
{
    internal Task<IResult> UndoBatchAsync(HttpContext context, string id, AvailabilityUndoInput input)
    {
        if (!Guid.TryParseExact(id, "D", out var batch) || batch == Guid.Empty || input.RevisionId == Guid.Empty)
            return Task.FromResult(Error(400, "invalid_request"));

        var request = new OperationRequest(input.OperationId, "availability.undo", $"{BatchResource}/{batch:D}",
            JsonSerializer.SerializeToElement(new { revisionId = input.RevisionId }));
        return RunAsync(context, input.OperationId, request, null, null);
    }

    private static async Task<(StockChange[]? Changes, IResult? Error)> ReadOriginalAsync(
        BakedWithLoveDbContext db, SiteState state, OperationRequest request, string author, CancellationToken token)
    {
        var id = Guid.ParseExact(request.Resource[(BatchResource.Length + 1)..], "D");
        var batch = await db.Set<StockBatch>().AsNoTracking()
            .SingleOrDefaultAsync(b => b.Id == id && b.AuthorId == author, token);
        if (batch == null) return (null, Error(404, "not_found"));
        if (batch.ReversesBatchId != null || batch.Sequence > state.Sequence ||
            await db.Set<StockBatch>().AnyAsync(b => b.ReversesBatchId == id, token))
            return (null, Error(422, "invalid_batch"));
        var revision = request.Content.GetProperty("revisionId").GetGuid();
        if (revision != batch.RevisionId || revision != state.PublishedRevisionId)
            return (null, Error(409, "revision_conflict"));

        var changes = await db.Set<StockChange>().AsNoTracking().Where(c => c.BatchId == id)
            .OrderBy(c => c.ProductId).ToArrayAsync(token);
        var expected = new Dictionary<Guid, long>();
        foreach (var change in changes)
        {
            if (change.ProductId == Guid.Empty || !expected.TryAdd(change.ProductId, change.ResultingVersion) ||
                change.ResultingVersion <= 0 || change.PreviousStatus == change.NewStatus ||
                change.PreviousStatus != changes[0].PreviousStatus || change.NewStatus != changes[0].NewStatus)
                return (null, Error(422, "invalid_batch"));
        }

        var operation = await db.Set<Operation>().AsNoTracking()
            .SingleOrDefaultAsync(o => o.AuthorId == author && o.OperationId == batch.OperationId, token);
        if (changes.Length == 0 || operation == null || !MatchesOriginal(batch, operation, changes))
            return (null, Error(422, "invalid_batch"));

        var conflict = await OperationVersions.CheckExpectedAsync(db, revision, expected, token);
        if (conflict != null) return (null, conflict);

        var inconsistent = await (from current in db.Set<StockChange>()
                                  join prior in db.Set<StockChange>() on current.ProductId equals prior.ProductId
                                  join other in db.Set<StockBatch>() on prior.BatchId equals other.Id
                                  where current.BatchId == id && other.Id != id &&
                                      (other.Sequence > batch.Sequence || prior.ResultingVersion >= current.ResultingVersion ||
                                       prior.ResultingVersion == current.ResultingVersion - 1 && prior.NewStatus != current.PreviousStatus)
                                  select other.Id).AnyAsync(token);
        if (inconsistent) return (null, Error(422, "invalid_batch"));
        return (changes, null);
    }

    private static bool MatchesOriginal(StockBatch batch, Operation operation, StockChange[] changes)
    {
        if (operation.OperationId == Guid.Empty || operation.ExpiresAtUtc != batch.CreatedAtUtc + LifetimeSeconds)
            return false;
        if (operation.ClearedAtUtc != null) return operation.ClearedAtUtc >= operation.ExpiresAtUtc;
        if (operation.Kind != "availability.batch" || operation.StatusCode != 201 ||
            operation.ConfirmedAtUtc != batch.CreatedAtUtc || operation.ResultJson == null ||
            operation.NormalizationVersion != OperationFingerprint.CurrentVersion || operation.Fingerprint == null)
            return false;

        var input = new AvailabilityBatchInput(batch.OperationId, batch.RevisionId,
            changes[0].NewStatus == StockStatus.Available ? "available" : "soldOut",
            changes.Select(c => new AvailabilityItem(c.ProductId, c.ResultingVersion - 1)).ToArray());
        var fingerprint = OperationFingerprint.Compute(BatchRequest(input), operation.NormalizationVersion.Value);
        if (!fingerprint.AsSpan().SequenceEqual(operation.Fingerprint)) return false;

        try
        {
            using var receipt = JsonDocument.Parse(operation.ResultJson);
            var stored = receipt.RootElement;
            if (!stored.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array ||
                items.GetArrayLength() != changes.Length) return false;
            var remaining = changes.ToDictionary(c => c.ProductId);
            var result = new List<OperationSuccess.Item>();
            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("productId", out var product) ||
                    product.ValueKind != JsonValueKind.String || !product.TryGetGuid(out var id) ||
                    !remaining.Remove(id, out var change)) return false;
                result.Add(new(id, change.ResultingVersion, change.NewStatus));
            }
            var expected = OperationSuccess.Batch(batch.Id, batch.RevisionId, batch.Sequence, result);
            using var comparison = JsonDocument.Parse(expected.Json!);
            return JsonElement.DeepEquals(stored, comparison.RootElement);
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
