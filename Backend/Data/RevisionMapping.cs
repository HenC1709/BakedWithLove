using System.Globalization;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.EntityFrameworkCore;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Data;

public static class RevisionMapping
{
    /// <summary>Prepara filas nuevas. Productos y fotos tienen identidad independiente y deben existir en el contexto o la base.</summary>
    public static Revision AddDraft(this BakedWithLoveDbContext db, MenuDraft draft,
        BusinessSchedule schedule, string authorId, DateTime createdAtUtc)
    {
        if (createdAtUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Se requiere fecha UTC.", nameof(createdAtUtc));

        var row = new Revision
        {
            Id = draft.Id,
            BaseRevisionId = draft.BaseRevisionId,
            RestoredFromId = draft.RestoredFromId,
            DraftVersion = draft.DraftVersion,
            AuthorId = authorId,
            CreatedAtUtc = createdAtUtc,
            MiddayStarts = (int)schedule.MiddayStarts.ToTimeSpan().TotalMinutes,
            AfternoonStarts = (int)schedule.AfternoonStarts.ToTimeSpan().TotalMinutes
        };
        db.Add(row);
        var position = 0;
        foreach (var item in draft.Items)
        {
            var product = item.Product;
            db.Add(ToRow(draft.Id, item, position++));
            foreach (var slot in product.Slots)
                db.Add(new ProductSlot(draft.Id, product.ProductId, slot));
        }

        // Una misma regla puede usarse en varias revisiones con distinta clave sombra.
        foreach (var day in schedule.WeeklyHours)
            db.Add(day with { }).Property<Guid>("RevisionId").CurrentValue = draft.Id;
        foreach (var day in schedule.SpecialDays)
            db.Add(day with { }).Property<Guid>("RevisionId").CurrentValue = draft.Id;
        return row;
    }

    internal static ProductEntryRow ToRow(Guid revisionId, DraftItem item, int position) => new()
    {
        RevisionId = revisionId,
        ProductId = item.Product.ProductId,
        Position = position,
        Visibility = item.Visibility,
        InitialAvailability = item.InitialAvailability,
        Name = item.Product.Name,
        Description = item.Product.Description,
        Category = item.Product.Category,
        PriceCop = item.Product.PriceCop,
        PhotoId = item.Product.PhotoId,
        Alt = item.Product.Alt,
        Ingredients = item.Product.Ingredients,
        Allergens = item.Product.Allergens,
        Vegetarian = item.Product.Vegetarian,
        Vegan = item.Product.Vegan
    };

    public static MenuDraft ReadDraft(this BakedWithLoveDbContext db, Guid id) =>
        ReadSnapshot(db, id, published: false);

    public static MenuRevision ReadPublished(this BakedWithLoveDbContext db, Guid id) =>
        MenuRevision.Rehydrate(ReadSnapshot(db, id, published: true));

    private static MenuDraft ReadSnapshot(BakedWithLoveDbContext db, Guid id, bool published)
    {
        var row = db.Set<Revision>().AsNoTracking().Single(r => r.Id == id);
        if (row.PublishedAtUtc.HasValue != published)
            throw new InvalidOperationException("La revisión no está en el estado solicitado.");

        var slots = db.Set<ProductSlot>().AsNoTracking().Where(s => s.RevisionId == id)
            .ToLookup(s => s.ProductId, s => s.Slot);
        var entries = db.Set<ProductEntryRow>().AsNoTracking().Where(e => e.RevisionId == id)
            .OrderBy(e => e.Position).ThenBy(e => e.ProductId)
            .Select(e => new { Entry = e, HasStock = db.Set<Stock>().Any(s => s.ProductId == e.ProductId) });

        var items = new List<DraftItem>();
        foreach (var result in entries)
        {
            var e = result.Entry;
            var item = ToItem(e, slots[e.ProductId]);
            item.Validate(result.HasStock);
            items.Add(item);
        }
        return new MenuDraft(id, row.BaseRevisionId, row.RestoredFromId, row.DraftVersion, items);
    }

    internal static DraftItem ToItem(ProductEntryRow e, IEnumerable<TimeSlot> slots)
    {
        var product = new ProductEntry(e.ProductId, e.Name, e.Description, e.Category, e.PriceCop, slots)
        {
            PhotoId = e.PhotoId,
            Alt = e.Alt,
            Ingredients = e.Ingredients,
            Allergens = e.Allergens,
            Vegetarian = e.Vegetarian,
            Vegan = e.Vegan
        };
        return new DraftItem(product, e.Visibility, e.InitialAvailability);
    }

    public static BusinessSchedule ReadSchedule(this BakedWithLoveDbContext db, Guid id)
    {
        var row = db.Set<Revision>().AsNoTracking().Single(r => r.Id == id);
        var week = db.Set<WeeklyDay>().AsNoTracking().Where(d => EF.Property<Guid>(d, "RevisionId") == id)
            .OrderBy(d => d.Weekday);
        var exceptions = db.Set<SpecialDay>().AsNoTracking().Where(d => EF.Property<Guid>(d, "RevisionId") == id)
            .OrderBy(d => d.LocalDate);
        return ToSchedule(row, week, exceptions);
    }

    internal static BusinessSchedule ToSchedule(Revision row, IEnumerable<WeeklyDay> week, IEnumerable<SpecialDay> exceptions) =>
        new(week, FormatTime(row.MiddayStarts), FormatTime(row.AfternoonStarts), exceptions);

    private static string FormatTime(int minutes) =>
        TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(minutes)).ToString("HH:mm", CultureInfo.InvariantCulture);
}
