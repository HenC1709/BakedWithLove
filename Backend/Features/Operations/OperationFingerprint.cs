using System.Buffers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using BakedWithLove.Api.Features.Authentication;

namespace BakedWithLove.Api.Features.Operations;

// El servidor elige el tipo y el recurso. El contenido es el DTO validado con sus versiones esperadas.
internal sealed record OperationRequest(Guid OperationId, string Kind, string Resource, JsonElement Content)
{
    internal static string? Permission(string? kind) => kind switch
    {
        "draft.create" or "draft.restore" or "draft.discard" or "product.create" or "product.replace" or "product.visibility"
            or "schedule.replace" or "gallery.replace" or "site.replace" or "photo.create" => EditorialIdentity.Edit,
        "publication.create" => EditorialIdentity.Publish,
        "availability.batch" or "availability.undo" => EditorialIdentity.Availability,
        _ => null
    };

    internal static bool Allows(ClaimsPrincipal principal, string? kind) =>
        Permission(kind) is { } permission && principal.HasClaim(EditorialIdentity.PermissionClaim, permission)
        && (kind != "draft.restore" || principal.HasClaim(EditorialIdentity.PermissionClaim, EditorialIdentity.Publish));
}

internal static class OperationFingerprint
{
    internal const int CurrentVersion = 1;

    internal static byte[] Compute(OperationRequest request, int version) => version switch
    {
        1 => VersionOne(request),
        _ => throw new NotSupportedException("Versión de normalización desconocida.")
    };

    private static byte[] VersionOne(OperationRequest request)
    {
        if (request.OperationId == Guid.Empty || OperationRequest.Permission(request.Kind) == null
            || string.IsNullOrWhiteSpace(request.Resource) || request.Content.ValueKind != JsonValueKind.Object)
            throw new JsonException("Solicitud incompleta.");

        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(1);
            writer.WriteStringValue(request.Kind);
            writer.WriteStringValue(request.Resource);
            Write(writer, request.Content, request.Kind, Scope.Root);
            writer.WriteEndArray();
        }
        return SHA256.HashData(buffer.WrittenSpan);
    }

    private enum Scope { Root, Product, Slots, Batch, Other }

    private static Scope Child(string kind, Scope parent, string name) => (kind, parent, name) switch
    {
        ("product.create" or "product.replace", Scope.Root, "product") => Scope.Product,
        (_, Scope.Product, "slots") => Scope.Slots,
        ("availability.batch", Scope.Root, "items") => Scope.Batch,
        _ => Scope.Other
    };

    private static void Write(Utf8JsonWriter writer, JsonElement value, string kind, Scope scope)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                string? previous = null;
                foreach (var property in value.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    if (property.Name == previous) throw new JsonException("Propiedad repetida.");
                    previous = property.Name;
                    writer.WritePropertyName(property.Name);
                    Write(writer, property.Value, kind, Child(kind, scope, property.Name));
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                IEnumerable<JsonElement> items = value.EnumerateArray();
                if (scope is Scope.Slots or Scope.Batch)
                    items = SortUnique(items, scope);
                foreach (var item in items)
                    Write(writer, item, kind, Scope.Other);
                writer.WriteEndArray();
                break;
            case JsonValueKind.String:
                writer.WriteStringValue(value.GetString());
                break;
            case JsonValueKind.Number:
                if (!value.TryGetInt64(out var number)) throw new JsonException("Se requiere un entero exacto.");
                writer.WriteNumberValue(number);
                break;
            default:
                value.WriteTo(writer);
                break;
        }
    }

    private static IEnumerable<JsonElement> SortUnique(IEnumerable<JsonElement> items, Scope scope)
    {
        var sorted = new SortedDictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var key = item;
            if (scope == Scope.Batch && (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("productId", out key)))
                throw new JsonException("Falta el identificador de producto.");
            if (key.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(key.GetString())
                || !sorted.TryAdd(key.GetString()!, item))
                throw new JsonException("Elemento inválido o repetido.");
        }
        return sorted.Values;
    }
}
