namespace BakedWithLove.Api.Features.Availability;

public enum StockStatus { Available, SoldOut }

/// <summary>Una versión operativa por producto, compartida por todas las franjas y revisiones.</summary>
public sealed class Availability
{
    public Guid ProductId { get; }
    public StockStatus Status { get; private set; }
    public long StockVersion { get; private set; }

    // EF recupera la versión almacenada sin ejecutar una nueva alta de producto.
    private Availability() { }

    public Availability(Guid productId, StockStatus initial)
    {
        if (productId == Guid.Empty) throw new ArgumentException("Falta el producto.", nameof(productId));
        if (!Enum.IsDefined(initial)) throw new ArgumentOutOfRangeException(nameof(initial));
        ProductId = productId;
        Status = initial;
    }

    public void Change(StockStatus status, long expectedVersion)
    {
        if (expectedVersion != StockVersion) throw new InvalidOperationException("Versión de disponibilidad obsoleta.");
        if (!Enum.IsDefined(status)) throw new ArgumentOutOfRangeException(nameof(status));
        StockVersion = checked(StockVersion + 1);
        Status = status;
    }
}
