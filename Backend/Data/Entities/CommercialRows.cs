using BakedWithLove.Api.Features.Availability;

namespace BakedWithLove.Api.Data.Entities;

// Instantes UTC en segundos Unix. Tras retirar el resultado solo quedan la clave y dos fechas.
public sealed class Operation
{
    public required string AuthorId { get; init; }
    public Guid OperationId { get; init; }
    public string? Kind { get; init; }
    public int? NormalizationVersion { get; init; }
    public byte[]? Fingerprint { get; init; }
    public int? StatusCode { get; init; }
    public string? ResultJson { get; init; }
    public long? ConfirmedAtUtc { get; init; }
    public long ExpiresAtUtc { get; init; }
    public long? ClearedAtUtc { get; init; }
}

public sealed record StockBatch(Guid Id, string AuthorId, Guid OperationId, Guid RevisionId,
    long Sequence, long CreatedAtUtc, Guid? ReversesBatchId);

public sealed record StockChange(Guid BatchId, Guid ProductId, StockStatus PreviousStatus,
    StockStatus NewStatus, long ResultingVersion);
