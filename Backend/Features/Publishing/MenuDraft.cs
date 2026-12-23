using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Features.Publishing;

public enum Visibility { Included, Retired }

public sealed record DraftItem(ProductEntry Product, Visibility Visibility, StockStatus? InitialAvailability)
{
    internal void Validate(bool hasStock)
    {
        if (!Enum.IsDefined(Visibility)) throw new ArgumentOutOfRangeException(nameof(Visibility));
        if (hasStock == InitialAvailability.HasValue ||
            InitialAvailability is { } initial && !Enum.IsDefined(initial))
            throw new ArgumentException("Solo las altas requieren disponibilidad inicial.");
    }
}

/// <summary>Las ediciones reemplazan fichas completas sin alterar la revisión de origen.</summary>
public sealed class MenuDraft
{
    private readonly Dictionary<Guid, DraftItem> items = [];
    public Guid Id { get; }
    public Guid? BaseRevisionId { get; }
    public Guid? RestoredFromId { get; }
    public long DraftVersion { get; private set; }
    public IReadOnlyCollection<DraftItem> Items => items.Values;

    public MenuDraft(MenuRevision? current = null, MenuRevision? restoreFrom = null)
        : this(Guid.NewGuid(), current?.Id, restoreFrom?.Id, 0, (restoreFrom ?? current)?.Entries ?? [])
    {
    }

    /// <summary>Leer una revisión almacenada no constituye una edición ni debe avanzar su versión.</summary>
    internal MenuDraft(Guid id, Guid? baseId, Guid? restoredFromId, long version, IEnumerable<DraftItem> entries)
    {
        if (id == Guid.Empty || id == baseId || id == restoredFromId || baseId == Guid.Empty || restoredFromId == Guid.Empty)
            throw new ArgumentException("Identidad de revisión inválida.");
        if (version < 0) throw new ArgumentOutOfRangeException(nameof(version));
        Id = id;
        BaseRevisionId = baseId;
        RestoredFromId = restoredFromId;
        DraftVersion = version;
        foreach (var entry in entries)
            items.Add(entry.Product.ProductId, entry);
    }

    /// <summary>La capa de aplicación obtiene las existencias vigentes por id, nunca del formulario.</summary>
    public void Save(DraftItem item, long expectedVersion, Stock? existing)
    {
        if (expectedVersion != DraftVersion) throw new InvalidOperationException("Borrador obsoleto.");
        if (existing is not null && existing.ProductId != item.Product.ProductId)
            throw new ArgumentException("La disponibilidad pertenece a otro producto.", nameof(existing));
        item.Validate(existing is not null);

        DraftVersion = NextVersion(DraftVersion);
        items[item.Product.ProductId] = item;
    }

    internal static long NextVersion(long current) => checked(current + 1);
}
