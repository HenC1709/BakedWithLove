using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Features.Operations;

internal sealed record AvailabilityBatchInput(Guid OperationId, Guid RevisionId, string Availability, AvailabilityItem[] Items);
internal sealed record AvailabilityItem(Guid ProductId, long StockVersion);

internal sealed partial class OperationJournal
{
    private const string BatchResource = "availability/batches";

    internal Task<IResult> CreateBatchAsync(HttpContext context, AvailabilityBatchInput input)
    {
        if (input.OperationId == Guid.Empty || input.RevisionId == Guid.Empty ||
            input.Availability is not ("available" or "soldOut") || input.Items == null ||
            input.Items.Any(i => i == null || i.ProductId == Guid.Empty || i.StockVersion < 0))
            return Task.FromResult(Error(400, "invalid_request"));

        return RunAsync(context, input.OperationId, BatchRequest(input), null, null);
    }

    private static OperationRequest BatchRequest(AvailabilityBatchInput input) =>
        new(input.OperationId, "availability.batch", BatchResource,
            JsonSerializer.SerializeToElement(new { input.RevisionId, input.Availability, input.Items }, JsonSerializerOptions.Web));

    private async Task<(OperationSuccess? Success, long? CreatedAt, IResult? Error)> StageBatchAsync(
        BakedWithLoveDbContext db, SiteState state, OperationRequest request, string author, long sequence,
        StockChange[]? original, CancellationToken token)
    {
        // OperationVersions ya comprobó revisión, pertenencia, duplicados y versiones bajo la reserva.
        Dictionary<Guid, Stock> stock;
        try
        {
            (_, _, stock) = await db.ReadPublishedSnapshotAsync(state, token);
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException or FormatException or InvalidCastException)
        {
            return (null, null, Error(503, "publication_unavailable"));
        }

        if (original != null && original.Any(c => stock[c.ProductId].Status != c.NewStatus))
            return (null, null, Error(422, "invalid_batch"));
        var target = original?[0].PreviousStatus ?? (request.Content.GetProperty("availability").GetString() == "available"
            ? StockStatus.Available : StockStatus.SoldOut);
        var products = original?.Select(c => c.ProductId) ??
            request.Content.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("productId").GetGuid());
        var batchId = Guid.NewGuid();
        var revisionId = state.PublishedRevisionId!.Value;
        var changes = new List<StockChange>();
        foreach (var id in products)
        {
            var current = stock[id];
            if (current.Status == target) return (null, null, Error(422, "invalid_batch"));
            changes.Add(new StockChange(batchId, id, current.Status, target, checked(current.StockVersion + 1)));
        }

        var items = new List<OperationSuccess.Item>(changes.Count);
        foreach (var change in changes)
        {
            var current = stock[change.ProductId];
            db.Attach(current);
            current.Change(target, current.StockVersion);
            items.Add(new(current.ProductId, current.StockVersion, current.Status));
        }
        var created = clock.GetUtcNow().ToUnixTimeSeconds();
        db.Add(new StockBatch(batchId, author, request.OperationId, revisionId, sequence, created, original?[0].BatchId));
        db.AddRange(changes);
        return (OperationSuccess.Batch(batchId, revisionId, sequence, items), created, null);
    }
}
