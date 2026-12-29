using System.Text.Json;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;

namespace BakedWithLove.Api.Features.Operations;

// Solo se construyen resultados de comandos con los campos de salida del contrato.
internal sealed class OperationSuccess
{
    internal int Status { get; }
    internal string? Json { get; }

    private OperationSuccess(int status, string? json) => (Status, Json) = (status, json);

    internal static OperationSuccess NoContent() => new(204, null);

    internal static OperationSuccess Draft(Guid draftId, long draftVersion) =>
        new(200, JsonSerializer.Serialize(new { draftId, draftVersion }));

    internal static OperationSuccess CreatedDraft(Guid draftId, long draftVersion, Guid? baseRevisionId) =>
        new(201, JsonSerializer.Serialize(new { draftId, draftVersion, baseRevisionId }));

    internal static OperationSuccess Product(Guid draftId, long draftVersion, Guid productId) =>
        new(201, JsonSerializer.Serialize(new { draftId, draftVersion, productId }));

    internal static OperationSuccess Publication(Guid revisionId, long sequence) =>
        new(201, JsonSerializer.Serialize(new { revisionId, sequence }));

    internal sealed record Item(Guid ProductId, long StockVersion, StockStatus Availability);

    internal static OperationSuccess Batch(Guid batchId, Guid revisionId, long sequence, IReadOnlyList<Item> changes) =>
        new(201, JsonSerializer.Serialize(new
        {
            batchId,
            revisionId,
            sequence,
            items = changes.Select(change => new
            {
                productId = change.ProductId,
                stockVersion = change.StockVersion,
                availability = change.Availability switch
                {
                    StockStatus.Available => "available",
                    StockStatus.SoldOut => "soldOut",
                    _ => throw new ArgumentOutOfRangeException(nameof(changes))
                }
            })
        }));

    internal static OperationSuccess FromStored(Operation row) => (row.StatusCode, row.ResultJson) switch
    {
        (204, null) => NoContent(),
        (200 or 201, not null) => new(row.StatusCode.Value, row.ResultJson),
        _ => throw new InvalidDataException("Resultado de operación inválido.")
    };

    internal IResult Replay() => Json == null
        ? Results.NoContent()
        : Results.Content(Json, "application/json", statusCode: Status);

    internal IResult Recovery(Guid operationId) => Results.Ok(new
    {
        operationId,
        status = Status,
        result = Json == null ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(Json)
    });
}
