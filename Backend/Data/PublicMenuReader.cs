using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Data;

internal static class PublicMenuReader
{
    internal static async Task<PublicMenuDto> ReadPublicMenuAsync(this BakedWithLoveDbContext db,
        TimeSlot? slot, TimeProvider clock, CancellationToken token)
    {
        var connection = (SqliteConnection)db.Database.GetDbConnection();
        connection.ConnectionString = new SqliteConnectionStringBuilder(connection.ConnectionString)
        {
            Mode = SqliteOpenMode.ReadOnly
        }.ToString();
        await db.Database.OpenConnectionAsync(token);
        await using var snapshot = connection.BeginTransaction(deferred: true);
        await using var enlisted = await db.Database.UseTransactionAsync(snapshot, token);

        // El primer SELECT fija tanto el puntero editorial como la secuencia operativa.
        var state = await db.Set<SiteState>().AsNoTracking().SingleAsync(token);
        var instant = clock.GetUtcNow();
        var (revision, schedule, stock) = await db.ReadPublishedSnapshotAsync(state, token);
        var menu = PublicMenuDto.Create(revision, state.Sequence, instant, schedule,
            stock.ToDictionary(pair => pair.Key, pair => pair.Value.Status), slot);
        await snapshot.CommitAsync(token);
        return menu;
    }

    // El lector público y el administrativo fijan su propia instantánea antes de leer SiteState.
    internal static async Task<(MenuRevision Revision, BusinessSchedule Schedule, Dictionary<Guid, Stock> Stock)>
        ReadPublishedSnapshotAsync(this BakedWithLoveDbContext db, SiteState state, CancellationToken token)
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Se requiere una instantánea de lectura.");
        if (state.Id != 1 || state.Sequence < 0 || state.PublishedRevisionId is not Guid id
            || id == Guid.Empty || id == state.DraftRevisionId)
            throw new InvalidOperationException("Estado público inválido.");

        var row = await db.Set<Revision>().AsNoTracking().SingleAsync(r => r.Id == id, token);
        if (row.PublishedAtUtc is null || row.PublishedAtUtc < row.CreatedAtUtc)
            throw new InvalidOperationException("Revisión sin publicación válida.");

        var assignments = await db.Set<ProductSlot>().AsNoTracking().Where(s => s.RevisionId == id)
            .Select(s => new { s.ProductId, s.Slot, Exists = db.Set<Slot>().Any(x => x.Code == s.Slot) })
            .ToListAsync(token);
        var slots = assignments.ToLookup(s => s.ProductId, s => s.Slot);
        var entries = await db.Set<ProductEntryRow>().AsNoTracking().Where(e => e.RevisionId == id)
            .OrderBy(e => e.Position).ThenBy(e => e.ProductId)
            .Select(e => new
            {
                Entry = e,
                ProductExists = db.Set<Product>().Any(p => p.Id == e.ProductId),
                PhotoValid = e.PhotoId == null || db.Set<Photo>().Any(p => p.Id == e.PhotoId && p.Validated)
            }).ToListAsync(token);

        var stock = await (from item in db.Set<Stock>().AsNoTracking()
                           join entry in db.Set<ProductEntryRow>() on item.ProductId equals entry.ProductId
                           where entry.RevisionId == id
                           select item)
            .ToDictionaryAsync(s => s.ProductId, token);
        if (assignments.Any(a => !a.Exists || !stock.ContainsKey(a.ProductId)))
            throw new InvalidOperationException("Asignación sin referencia válida.");

        var items = new List<DraftItem>();
        foreach (var result in entries)
        {
            var e = result.Entry;
            if (!result.ProductExists || e.Position < 0 || (e.Visibility == Visibility.Included && !result.PhotoValid)
                || !stock.TryGetValue(e.ProductId, out var current) || !Enum.IsDefined(current.Status) || current.StockVersion < 0)
                throw new InvalidOperationException("Ficha publicada inconsistente.");
            items.Add(RevisionMapping.ToItem(e, slots[e.ProductId]));
        }
        var revision = MenuRevision.Rehydrate(new MenuDraft(id, row.BaseRevisionId, row.RestoredFromId,
            row.DraftVersion, items));
        var week = await db.Set<WeeklyDay>().AsNoTracking()
            .Where(d => EF.Property<Guid>(d, "RevisionId") == id).ToListAsync(token);
        var exceptions = await db.Set<SpecialDay>().AsNoTracking()
            .Where(d => EF.Property<Guid>(d, "RevisionId") == id).ToListAsync(token);
        var schedule = RevisionMapping.ToSchedule(row, week, exceptions);
        return (revision, schedule, stock);
    }
}
