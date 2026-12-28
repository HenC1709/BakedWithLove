using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.EntityFrameworkCore;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Features.Operations;

internal sealed record DraftSnapshot(Guid Id, Guid? BaseRevisionId, Guid? RestoredFromId, long DraftVersion,
    IReadOnlyList<DraftItem> Items, BusinessSchedule Schedule);

internal abstract record DraftDecision
{
    private DraftDecision() { }
    internal sealed record Create(BusinessSchedule? InitialSchedule = null) : DraftDecision;
    internal sealed record Discard : DraftDecision;
    internal sealed record SaveProduct(DraftItem Item) : DraftDecision;
    internal sealed record ChangeVisibility(Visibility Value) : DraftDecision;
    internal sealed record SaveSchedule(BusinessSchedule Schedule) : DraftDecision;
    internal sealed record Reject(DraftError Reason, Dictionary<string, string[]>? Errors = null) : DraftDecision;
}

internal enum DraftError { NotFound, InvalidProduct, InvalidSchedule }

internal sealed partial class OperationJournal
{
    private async Task<(OperationSuccess? Success, IResult? Error)> StageDraftAsync(
        BakedWithLoveDbContext db, SiteState state, OperationRequest request, string author,
        DraftChange decide, CancellationToken token)
    {
        if (request.Kind is not ("draft.create" or "draft.restore" or "draft.discard" or "product.create"
            or "product.replace" or "product.visibility" or "schedule.replace"))
            return (null, Error(400, "invalid_request"));

        var restoring = request.Kind == "draft.restore";
        var creating = restoring || request.Kind == "draft.create";
        if (!restoring && request.Content.TryGetProperty("sourceRevisionId", out _))
            return (null, Error(400, "invalid_request"));
        Guid? restoredFrom = null;
        if (restoring)
        {
            if (!OperationVersions.Id(request.Content, "sourceRevisionId", out var sourceId))
                return (null, Error(400, "invalid_request"));
            if (sourceId == state.PublishedRevisionId) return (null, Error(409, "revision_conflict"));
            restoredFrom = sourceId;
        }

        var id = creating ? restoredFrom ?? state.PublishedRevisionId : state.DraftRevisionId;
        Revision? row;
        DraftSnapshot? snapshot;
        try
        {
            row = id is Guid key ? await db.Set<Revision>().FindAsync([key], token) : null;
            if (id != null && (row == null || row.PublishedAtUtc.HasValue != creating))
                return (null, restoring ? Error(404, "not_found") : Unavailable());
            if (restoring && !await ValidSourceAsync(db, row!, token))
                return (null, Error(503, "publication_unavailable"));
            snapshot = row == null ? null : await SnapshotAsync(db, row, token);
            if (restoring && !snapshot!.Items.Any(i => i.Visibility == Visibility.Included))
                return (null, Error(503, "publication_unavailable"));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException ||
            restoring && error is FormatException or InvalidCastException or OverflowException)
        {
            // Datos almacenados incoherentes. No atribuirlos al formulario ni preparar cambios.
            return (null, restoring ? Error(503, "publication_unavailable") : Unavailable());
        }
        var decision = decide(snapshot);
        switch (decision)
        {
            case DraftDecision.Reject rejected:
                return (null, Rejection(rejected));
            case DraftDecision.Create create when creating:
                var schedule = snapshot?.Schedule ?? create.InitialSchedule;
                if (schedule == null || (snapshot != null && create.InitialSchedule != null))
                    return (null, Error(400, "invalid_request"));
                var draft = new MenuDraft(Guid.NewGuid(), state.PublishedRevisionId, restoredFrom, 0, snapshot?.Items ?? []);
                db.AddDraft(draft, schedule, author, clock.GetUtcNow().UtcDateTime);
                state.DraftRevisionId = draft.Id;
                return (OperationSuccess.CreatedDraft(draft.Id, draft.DraftVersion, draft.BaseRevisionId), null);
            case DraftDecision.Discard when request.Kind == "draft.discard":
                state.DraftRevisionId = null;
                db.Remove(row!);
                return (OperationSuccess.NoContent(), null);
            case DraftDecision.SaveSchedule hours when request.Kind == "schedule.replace":
                StageSchedule(db, row!, hours.Schedule);
                break;
            case DraftDecision.ChangeVisibility change when request.Kind == "product.visibility":
                if (!Guid.TryParseExact(request.Resource, "D", out var target) || target == Guid.Empty)
                    return (null, Error(400, "invalid_request"));
                var entry = db.Set<ProductEntryRow>().Local.SingleOrDefault(e => e.RevisionId == row!.Id && e.ProductId == target);
                if (entry == null) return (null, Error(404, "not_found"));
                if (!Enum.IsDefined(change.Value) || entry.Visibility == change.Value)
                    return (null, Error(422, "invalid_product"));
                entry.Visibility = change.Value;
                break;
            case DraftDecision.SaveProduct product when request.Kind is "product.create" or "product.replace":
                var failure = await StageProductAsync(db, row!, request, product.Item, token);
                if (failure != null) return (null, failure);
                break;
            default:
                return (null, Error(400, "invalid_request"));
        }

        row!.DraftVersion = MenuDraft.NextVersion(row.DraftVersion);
        return (request.Kind == "product.create" && decision is DraftDecision.SaveProduct added
            ? OperationSuccess.Product(row.Id, row.DraftVersion, added.Item.Product.ProductId)
            : OperationSuccess.Draft(row.Id, row.DraftVersion), null);
    }

    private static async Task<bool> ValidSourceAsync(BakedWithLoveDbContext db, Revision source, CancellationToken token)
    {
        if (source.PublishedAtUtc < source.CreatedAtUtc || source.DraftVersion < 0) return false;
        foreach (var reference in new[] { source.BaseRevisionId, source.RestoredFromId })
            if (reference is Guid id && (id == source.Id ||
                !await db.Set<Revision>().AnyAsync(r => r.Id == id && r.PublishedAtUtc != null, token)))
                return false;

        var entries = db.Set<ProductEntryRow>().Where(e => e.RevisionId == source.Id);
        if (await entries.AnyAsync(e => e.Position < 0 || !db.Set<Product>().Any(p => p.Id == e.ProductId), token))
            return false;
        return !await db.Set<ProductSlot>().AnyAsync(s => s.RevisionId == source.Id &&
            (!entries.Any(e => e.ProductId == s.ProductId) || !db.Set<Slot>().Any(slot => slot.Code == s.Slot)), token);
    }

    private static IResult Rejection(DraftDecision.Reject rejected)
    {
        var (status, code) = rejected.Reason switch
        {
            DraftError.NotFound => (404, "not_found"),
            DraftError.InvalidProduct => (422, "invalid_product"),
            DraftError.InvalidSchedule => (422, "invalid_schedule"),
            _ => (400, "invalid_request")
        };
        var fields = new Dictionary<string, object?> { ["code"] = code };
        if (rejected.Errors != null) fields["errors"] = rejected.Errors;
        return Results.Problem(statusCode: status, extensions: fields);
    }

    private static async Task<DraftSnapshot> SnapshotAsync(BakedWithLoveDbContext db, Revision row,
        CancellationToken token)
    {
        var slots = await db.Set<ProductSlot>().Where(x => x.RevisionId == row.Id).ToListAsync(token);
        var byProduct = slots.ToLookup(x => x.ProductId, x => x.Slot);
        var entries = await db.Set<ProductEntryRow>().Where(x => x.RevisionId == row.Id)
            .OrderBy(x => x.Position).ThenBy(x => x.ProductId)
            .Select(x => new
            {
                Entry = x,
                HasStock = db.Set<Stock>().Any(s => s.ProductId == x.ProductId),
                ValidPhoto = x.PhotoId == null || db.Set<Photo>().Any(p => p.Id == x.PhotoId && p.Validated)
            })
            .ToListAsync(token);
        var items = new List<DraftItem>();
        foreach (var entry in entries)
        {
            if (!entry.ValidPhoto) throw new InvalidOperationException("Referencia de foto inválida.");
            var item = RevisionMapping.ToItem(entry.Entry, byProduct[entry.Entry.ProductId]);
            item.Validate(entry.HasStock);
            if (row.PublishedAtUtc != null)
            {
                item.Validate(true);
                if (item.Visibility == Visibility.Included) item.Product.ValidateForPublication();
            }
            items.Add(item);
        }
        var week = await db.Set<WeeklyDay>().Where(d => EF.Property<Guid>(d, "RevisionId") == row.Id)
            .OrderBy(d => d.Weekday).ToListAsync(token);
        var special = await db.Set<SpecialDay>().Where(d => EF.Property<Guid>(d, "RevisionId") == row.Id)
            .OrderBy(d => d.LocalDate).ToListAsync(token);
        var schedule = RevisionMapping.ToSchedule(row, week.Select(d => d with { }), special.Select(d => d with { }));
        return new(row.Id, row.BaseRevisionId, row.RestoredFromId, row.DraftVersion, items.AsReadOnly(), schedule);
    }

    // El contexto privado contiene únicamente las filas editoriales de la revisión leída.
    private static async Task<IResult?> StageProductAsync(BakedWithLoveDbContext db, Revision row,
        OperationRequest request, DraftItem item, CancellationToken token)
    {
        var product = item.Product;
        var id = product.ProductId;
        var entries = db.Set<ProductEntryRow>().Local;
        var existing = entries.SingleOrDefault(e => e.RevisionId == row.Id && e.ProductId == id);
        if (request.Kind == "product.create")
        {
            if (item.Visibility != Visibility.Included || item.InitialAvailability == null
                || await db.Set<Product>().AnyAsync(p => p.Id == id, token))
                return Error(422, "invalid_product");
        }
        else
        {
            if (!Guid.TryParseExact(request.Resource, "D", out var target) || target != id)
                return Error(400, "invalid_request");
            if (existing == null) return Error(404, "not_found");
            if (existing.Visibility != item.Visibility ||
                existing.InitialAvailability.HasValue != item.InitialAvailability.HasValue)
                return Error(422, "invalid_product");
        }
        if (item.InitialAvailability is { } initial && !Enum.IsDefined(initial))
            return Error(422, "invalid_product");
        if (product.PhotoId is Guid photo && !await db.Set<Photo>().AnyAsync(p => p.Id == photo && p.Validated, token))
            return Error(422, "invalid_product");

        if (existing == null)
        {
            db.Add(new Product(id));
            var last = entries.Where(e => e.RevisionId == row.Id).Select(e => e.Position).DefaultIfEmpty(-1).Max();
            db.Add(RevisionMapping.ToRow(row.Id, item, checked(last + 1)));
        }
        else
            db.Entry(existing).CurrentValues.SetValues(RevisionMapping.ToRow(row.Id, item, existing.Position));

        var previous = db.Set<ProductSlot>().Local.Where(s => s.RevisionId == row.Id && s.ProductId == id).ToArray();
        db.RemoveRange(previous.Where(s => !product.Slots.Contains(s.Slot)));
        foreach (var slot in product.Slots.Except(previous.Select(s => s.Slot)))
            db.Add(new ProductSlot(row.Id, id, slot));
        return null;
    }

    private static void StageSchedule(BakedWithLoveDbContext db, Revision row, BusinessSchedule schedule)
    {
        row.MiddayStarts = (int)schedule.MiddayStarts.ToTimeSpan().TotalMinutes;
        row.AfternoonStarts = (int)schedule.AfternoonStarts.ToTimeSpan().TotalMinutes;
        foreach (var day in schedule.WeeklyHours)
        {
            var previous = db.Set<WeeklyDay>().Local.Single(d => d.Weekday == day.Weekday);
            db.Entry(previous).CurrentValues.SetValues(day);
        }

        var pending = schedule.SpecialDays.ToDictionary(d => d.LocalDate);
        foreach (var previous in db.Set<SpecialDay>().Local.ToArray())
        {
            if (pending.Remove(previous.LocalDate, out var replacement))
                db.Entry(previous).CurrentValues.SetValues(replacement);
            else
                db.Remove(previous);
        }
        foreach (var day in pending.Values)
            db.Add(day with { }).Property<Guid>("RevisionId").CurrentValue = row.Id;
    }
}
