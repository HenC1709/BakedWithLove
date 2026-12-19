using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Publishing;

namespace BakedWithLove.Api.Data.Entities;

public sealed record Product(Guid Id);
public sealed record Slot(TimeSlot Code);
public sealed record ProductSlot(Guid RevisionId, Guid ProductId, TimeSlot Slot);

/// <summary>La fila reúne los campos de DraftItem y ProductEntry. Las franjas se guardan por separado.</summary>
public sealed class ProductEntryRow
{
    public Guid RevisionId { get; init; }
    public Guid ProductId { get; init; }
    public required string Name { get; set; }
    public required string Description { get; set; }
    public ProductCategory Category { get; set; }
    public int? PriceCop { get; set; }
    public int Position { get; set; }
    public Visibility Visibility { get; set; }
    public StockStatus? InitialAvailability { get; set; }
    public Guid? PhotoId { get; set; }
    public string? Alt { get; set; }
    public string? Ingredients { get; set; }
    public string? Allergens { get; set; }
    public bool? Vegetarian { get; set; }
    public bool? Vegan { get; set; }
}

public sealed record Photo(Guid Id, string StorageKey, string Format, int Width, int Height,
    long SizeBytes, bool Validated);
