using System.Text.Json;
using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Publishing;
using Microsoft.EntityFrameworkCore;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Features.Operations;

internal sealed partial class OperationJournal
{
    internal Task<IResult> PublishAsync(HttpContext context, Guid operationId, Guid draftId,
        long draftVersion, Guid? baseRevisionId)
    {
        var content = JsonSerializer.SerializeToElement(new { draftId, draftVersion, baseRevisionId });
        var request = new OperationRequest(operationId, "publication.create", "publications", content);
        return RunAsync(context, operationId, request, null, null);
    }

    private async Task<IResult?> SealPublicationAsync(BakedWithLoveDbContext db, SiteState state,
        OperationRequest request, string author, CancellationToken token)
    {
        var row = await db.Set<Revision>().FindAsync([state.DraftRevisionId!.Value], token);
        if (row == null || row.PublishedAtUtc != null) return Error(409, "draft_conflict");

        DraftSnapshot snapshot;
        DraftDto? baseline = null;
        try
        {
            snapshot = await SnapshotAsync(db, row, token);
            if (row.BaseRevisionId is Guid baseId)
            {
                var source = await db.Set<Revision>().AsNoTracking().SingleAsync(r => r.Id == baseId, token);
                if (source.PublishedAtUtc == null) return Unavailable();
                baseline = DraftDto.From(await SnapshotAsync(db, source, token));
            }
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or FormatException)
        {
            return Unavailable();
        }

        if (!snapshot.Items.Any(i => i.Visibility == Visibility.Included))
            return InvalidPublication("La carta no contiene productos incluidos.");
        var ids = snapshot.Items.Select(i => i.Product.ProductId).ToArray();
        var stock = await db.Set<Stock>().AsNoTracking().Where(s => ids.Contains(s.ProductId))
            .ToDictionaryAsync(s => s.ProductId, token);
        var draft = new MenuDraft(snapshot.Id, snapshot.BaseRevisionId, snapshot.RestoredFromId,
            snapshot.DraftVersion, snapshot.Items);
        var reviewedVersion = request.Content.GetProperty("draftVersion").GetInt64();
        (MenuRevision Revision, IReadOnlyList<Stock> NewStock) prepared;
        try
        {
            prepared = MenuRevision.Prepare(draft, reviewedVersion, state.PublishedRevisionId, stock);
        }
        catch (InvalidOperationException)
        {
            return Error(422, "invalid_product");
        }

        var editorial = snapshot with { Items = prepared.Revision.Entries };
        if (baseline != null && DraftDto.From(editorial).ChangesFrom(baseline).Count == 0)
            return InvalidPublication("No hay diferencias editoriales.");

        var newIds = prepared.NewStock.Select(s => s.ProductId).ToArray();
        if (newIds.Length > 0 && await (from entry in db.Set<ProductEntryRow>()
                                        join revision in db.Set<Revision>() on entry.RevisionId equals revision.Id
                                        where revision.PublishedAtUtc != null && newIds.Contains(entry.ProductId)
                                        select entry.ProductId).AnyAsync(token))
            return Unavailable();

        var entries = prepared.Revision.Entries.ToDictionary(i => i.Product.ProductId);
        foreach (var entry in db.Set<ProductEntryRow>().Local.Where(e => e.RevisionId == row.Id).ToArray())
        {
            if (entries.TryGetValue(entry.ProductId, out var item))
                entry.InitialAvailability = item.InitialAvailability;
            else
                db.Remove(entry);
        }
        db.AddRange(prepared.NewStock);
        state.DraftRevisionId = null;
        await db.SaveChangesAsync(token);

        var publishedAt = clock.GetUtcNow().UtcDateTime;
        if (publishedAt < row.CreatedAtUtc) return Unavailable();
        db.Entry(row).Property(r => r.AuthorId).CurrentValue = author;
        row.PublishedAtUtc = publishedAt;
        await db.SaveChangesAsync(token);

        state.PublishedRevisionId = prepared.Revision.Id;
        return null;
    }

    private static IResult InvalidPublication(string title) =>
        Results.Problem(statusCode: 422, title: title,
            extensions: new Dictionary<string, object?> { ["code"] = "invalid_publication" });
}
