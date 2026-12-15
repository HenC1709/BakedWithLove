using System.Collections.Frozen;

namespace BakedWithLove.Api.Features.Catalog;

public enum TimeSlot { Morning, Midday, Afternoon }
public enum ProductCategory { Breakfast, MorningDesserts, Lunch, AfternoonDesserts, Drinks }

/// <summary>Una ficha por revisión. El identificador del producto se conserva al editarla.</summary>
public sealed class ProductEntry
{
    public Guid ProductId { get; }
    public string Name { get; }
    public string Description { get; }
    public ProductCategory Category { get; }
    public int? PriceCop { get; }
    public FrozenSet<TimeSlot> Slots { get; }
    public Guid? PhotoId { get; init; }
    public string? Alt { get; init; }
    public string? Ingredients { get; init; }
    public string? Allergens { get; init; }
    public bool? Vegetarian { get; init; }
    public bool? Vegan { get; init; }

    public ProductEntry(Guid productId, string name, string description, ProductCategory category,
        int? priceCop, IEnumerable<TimeSlot> slots)
    {
        if (productId == Guid.Empty) throw new ArgumentException("Falta el producto.", nameof(productId));
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(description);
        if (!Enum.IsDefined(category)) throw new ArgumentOutOfRangeException(nameof(category));
        if (priceCop < 0) throw new ArgumentOutOfRangeException(nameof(priceCop));

        var assigned = new HashSet<TimeSlot>();
        foreach (var slot in slots ?? throw new ArgumentNullException(nameof(slots)))
        {
            if (!Enum.IsDefined(slot) || !assigned.Add(slot))
                throw new ArgumentException("Franja desconocida o repetida.", nameof(slots));
        }
        if (assigned.Count == 0) throw new ArgumentException("Falta una franja.", nameof(slots));

        ProductId = productId;
        Name = name.Trim();
        Description = description.Trim();
        Category = category;
        PriceCop = priceCop;
        Slots = assigned.ToFrozenSet();
    }

    /// <summary>El precio pendiente se distingue de un importe explícito de cero pesos.</summary>
    public void ValidateForPublication()
    {
        if (Name.Length == 0 || Description.Length == 0 || PriceCop is null)
            throw new InvalidOperationException("Faltan datos de la ficha para publicar.");
        if (PhotoId == Guid.Empty || (PhotoId.HasValue && string.IsNullOrWhiteSpace(Alt)))
            throw new InvalidOperationException("La foto requiere identificador y texto alternativo.");
    }
}
