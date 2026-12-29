using BakedWithLove.Api.Features.Catalog;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Features.Publishing;

/// <summary>Instantánea editorial. S8 deberá confirmar la revisión y las altas en una misma transacción.</summary>
public sealed class MenuRevision
{
    public Guid Id { get; }
    public Guid? BaseRevisionId { get; }
    public Guid? RestoredFromId { get; }
    public long DraftVersion { get; }
    public IReadOnlyList<DraftItem> Entries { get; }

    private MenuRevision(MenuDraft draft, List<DraftItem> entries)
    {
        Id = draft.Id;
        BaseRevisionId = draft.BaseRevisionId;
        RestoredFromId = draft.RestoredFromId;
        DraftVersion = draft.DraftVersion;
        Entries = entries.AsReadOnly();
    }

    internal static MenuRevision Rehydrate(MenuDraft snapshot)
    {
        foreach (var entry in snapshot.Items)
        {
            entry.Validate(hasStock: true);
            if (entry.Visibility == Visibility.Included) entry.Product.ValidateForPublication();
        }
        return new MenuRevision(snapshot, snapshot.Items.ToList());
    }

    internal static bool RetainsEntry(bool included, bool hasStock) => included || hasStock;

    public static (MenuRevision Revision, IReadOnlyList<Stock> NewStock) Prepare(
        MenuDraft draft, long reviewedVersion, Guid? currentRevisionId,
        IReadOnlyDictionary<Guid, Stock> stock)
    {
        if (draft.DraftVersion != reviewedVersion || draft.BaseRevisionId != currentRevisionId)
            throw new InvalidOperationException("La versión revisada cambió.");

        var entries = new List<DraftItem>();
        var additions = new List<Stock>();
        foreach (var entry in draft.Items)
        {
            var id = entry.Product.ProductId;
            var included = entry.Visibility == Visibility.Included;
            if (included) entry.Product.ValidateForPublication();
            var hasStock = stock.TryGetValue(id, out var existing);
            if (!RetainsEntry(included, hasStock)) continue;
            if (hasStock)
            {
                if (existing!.ProductId != id || entry.InitialAvailability.HasValue)
                    throw new InvalidOperationException("Disponibilidad incompatible con la revisión.");
            }
            else
            {
                var initial = entry.InitialAvailability ??
                    throw new InvalidOperationException("Falta disponibilidad para el producto.");
                additions.Add(new Stock(id, initial));
            }
            entries.Add(entry with { InitialAvailability = null });
        }

        return (new MenuRevision(draft, entries), additions.AsReadOnly());
    }

    public IEnumerable<ProductEntry> VisibleProducts(TimeSlot? slot = null) =>
        Entries.Where(entry => entry.Visibility == Visibility.Included &&
            (slot is null || entry.Product.Slots.Contains(slot.Value)))
            .Select(entry => entry.Product);
}
