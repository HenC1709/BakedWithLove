using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Features.Publishing;

public enum Visibility { Included, Retired }

public sealed record DraftItem(ProductEntry Product, Visibility Visibility, StockStatus? InitialAvailability);

/// <summary>Las ediciones reemplazan fichas completas sin alterar la revisión de origen.</summary>
public sealed class MenuDraft
{
    private readonly Dictionary<Guid, DraftItem> items = [];
    public Guid Id { get; } = Guid.NewGuid();
    public Guid? BaseRevisionId { get; }
    public long DraftVersion { get; private set; }
    public IReadOnlyCollection<DraftItem> Items => items.Values;

    public MenuDraft(MenuRevision? current = null, MenuRevision? restoreFrom = null)
    {
        BaseRevisionId = current?.Id;
        var source = restoreFrom ?? current;
        if (source is null) return;
        foreach (var entry in source.Entries)
            items.Add(entry.Product.ProductId, entry);
    }

    /// <summary>La capa de aplicación obtiene las existencias vigentes por id, nunca del formulario.</summary>
    public void Save(DraftItem item, long expectedVersion, Stock? existing)
    {
        if (expectedVersion != DraftVersion) throw new InvalidOperationException("Borrador obsoleto.");
        if (!Enum.IsDefined(item.Visibility)) throw new ArgumentOutOfRangeException(nameof(item));
        if (existing is not null && existing.ProductId != item.Product.ProductId)
            throw new ArgumentException("La disponibilidad pertenece a otro producto.", nameof(existing));
        if ((existing is null) != item.InitialAvailability.HasValue ||
            item.InitialAvailability is { } initial && !Enum.IsDefined(initial))
            throw new ArgumentException("Solo las altas requieren disponibilidad inicial.", nameof(item));

        DraftVersion = checked(DraftVersion + 1);
        items[item.Product.ProductId] = item;
    }
}
