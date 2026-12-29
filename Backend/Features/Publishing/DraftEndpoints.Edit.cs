using System.Text.Json;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Features.Scheduling;

namespace BakedWithLove.Api.Features.Publishing;

internal static partial class DraftEndpoints
{
    private sealed record ProductInput(string Name, string Description, string Category, int? PriceCop,
        string[] Slots, Guid? PhotoId = null, string? Alt = null, string? Ingredients = null,
        string? Allergens = null, bool? Vegetarian = null, bool? Vegan = null);

    private sealed record ScheduleInput(Guid DraftId, long DraftVersion, WeeklyDay[] WeeklyHours, string MiddayStarts, string AfternoonStarts,
        SpecialDay[] Exceptions);

    private static IResult InvalidRequest() => OperationJournal.Error(400, "invalid_request");

    private static async Task<OperationRequest?> ReadEdit(HttpContext http, string kind, string resource)
    {
        if (!http.Request.HasJsonContentType()) return null;
        try
        {
            var fields = await http.Request.ReadFromJsonAsync<Dictionary<string, JsonElement>>(Input, http.RequestAborted);
            if (fields == null || !fields.Remove("operationId", out var key) || key.ValueKind != JsonValueKind.String
                || !key.TryGetGuid(out var operationId) || operationId == Guid.Empty
                || !fields.TryGetValue("draftId", out var id) || id.ValueKind != JsonValueKind.String
                || !id.TryGetGuid(out var draftId) || draftId == Guid.Empty
                || !fields.TryGetValue("draftVersion", out var version) || version.ValueKind != JsonValueKind.Number
                || !version.TryGetInt64(out var expected) || expected < 0)
                return null;
            // Conservar las huellas ya emitidas por los demás tipos de edición.
            if (kind == "product.visibility") fields["draftId"] = JsonSerializer.SerializeToElement(draftId);
            return new(operationId, kind, resource, JsonSerializer.SerializeToElement(fields, Input));
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static async Task<IResult> EditVisibility(HttpContext http, OperationJournal journal, string id)
    {
        if (!Guid.TryParseExact(id, "D", out var target) || target == Guid.Empty) return InvalidRequest();
        var request = await ReadEdit(http, "product.visibility", target.ToString("D"));
        if (request == null) return InvalidRequest();
        var body = request.Content;
        if (body.TryGetProperty("availability", out _) || body.TryGetProperty("stockVersion", out _))
            return OperationJournal.Error(422, "invalid_product");
        if (!body.TryGetProperty("visibility", out var value) || value.ValueKind != JsonValueKind.String ||
            body.EnumerateObject().Any(p => p.Name is not ("draftId" or "draftVersion" or "visibility")))
            return InvalidRequest();

        Visibility? visibility = value.GetString() switch
        {
            "included" => Visibility.Included,
            "retired" => Visibility.Retired,
            _ => null
        };
        if (visibility == null) return InvalidRequest();
        return await journal.ExecuteAsync(http, request, _ => new DraftDecision.ChangeVisibility(visibility.Value));
    }

    private static async Task<IResult> EditProduct(HttpContext http, OperationJournal journal, string? id)
    {
        var target = Guid.Empty;
        if (id != null && (!Guid.TryParseExact(id, "D", out target) || target == Guid.Empty))
            return InvalidRequest();
        var request = await ReadEdit(http, id == null ? "product.create" : "product.replace",
            id == null ? "draft/products" : target.ToString("D"));
        if (request == null) return InvalidRequest();
        var body = request.Content;
        if (!body.TryGetProperty("product", out var product) || product.ValueKind != JsonValueKind.Object)
            return InvalidRequest();
        if (body.TryGetProperty("availability", out _) || product.TryGetProperty("availability", out _)
            || body.TryGetProperty("stockVersion", out _) || product.TryGetProperty("stockVersion", out _))
            return OperationJournal.Error(422, "invalid_product");
        if (body.EnumerateObject().Any(p => p.Name is not ("draftId" or "draftVersion" or "product" or "initialAvailability")))
            return InvalidRequest();

        StockStatus? initial = null;
        if (body.TryGetProperty("initialAvailability", out var choice))
        {
            if (choice.ValueKind != JsonValueKind.String) return OperationJournal.Error(422, "invalid_product");
            initial = choice.GetString() switch
            {
                "available" => StockStatus.Available,
                "soldOut" => StockStatus.SoldOut,
                _ => null
            };
            if (initial == null) return OperationJournal.Error(422, "invalid_product");
        }

        ProductInput input;
        try
        {
            input = product.Deserialize<ProductInput>(Input)!;
        }
        catch (JsonException)
        {
            return InvalidRequest();
        }

        ProductEntry entry;
        try
        {
            entry = ToEntry(input, id == null ? Guid.NewGuid() : target);
        }
        catch (ArgumentException)
        {
            return OperationJournal.Error(422, "invalid_product");
        }

        return await journal.ExecuteAsync(http, request, snapshot =>
        {
            var previous = snapshot!.Items.SingleOrDefault(i => i.Product.ProductId == entry.ProductId);
            if (id != null && previous == null) return new DraftDecision.Reject(DraftError.NotFound);
            return new DraftDecision.SaveProduct(new(entry, previous?.Visibility ?? Visibility.Included, initial));
        });
    }

    private static ProductEntry ToEntry(ProductInput input, Guid id)
    {
        if (string.IsNullOrWhiteSpace(input.Name) || string.IsNullOrWhiteSpace(input.Description)
            || input.Slots == null || input.PhotoId == Guid.Empty
            || (input.PhotoId.HasValue ? string.IsNullOrWhiteSpace(input.Alt) : input.Alt != null))
            throw new ArgumentException();

        var category = input.Category switch
        {
            "breakfast" => ProductCategory.Breakfast,
            "morningDesserts" => ProductCategory.MorningDesserts,
            "lunch" => ProductCategory.Lunch,
            "afternoonDesserts" => ProductCategory.AfternoonDesserts,
            "drinks" => ProductCategory.Drinks,
            _ => throw new ArgumentException()
        };
        var slots = input.Slots.Select(slot => slot switch
        {
            "morning" => TimeSlot.Morning,
            "midday" => TimeSlot.Midday,
            "afternoon" => TimeSlot.Afternoon,
            _ => throw new ArgumentException()
        });
        return new ProductEntry(id, input.Name, input.Description, category, input.PriceCop, slots)
        {
            PhotoId = input.PhotoId,
            Alt = input.Alt,
            Ingredients = input.Ingredients,
            Allergens = input.Allergens,
            Vegetarian = input.Vegetarian,
            Vegan = input.Vegan
        };
    }

    private static async Task<IResult> EditSchedule(HttpContext http, OperationJournal journal)
    {
        var request = await ReadEdit(http, "schedule.replace", "draft/schedule");
        if (request == null) return InvalidRequest();
        BusinessSchedule schedule;
        try
        {
            var input = request.Content.Deserialize<ScheduleInput>(Input)!;
            if (input.WeeklyHours == null || input.WeeklyHours.Any(d => d == null))
                return InvalidSchedule("weeklyHours");
            if (input.Exceptions == null || input.Exceptions.Any(d => d == null))
                return InvalidSchedule("exceptions");
            schedule = new(input.WeeklyHours, input.MiddayStarts, input.AfternoonStarts, input.Exceptions);
        }
        catch (JsonException)
        {
            return InvalidRequest();
        }
        catch (ArgumentException error)
        {
            return InvalidSchedule(error.ParamName ?? "schedule");
        }
        return await journal.ExecuteAsync(http, request, _ => new DraftDecision.SaveSchedule(schedule));
    }

    private static IResult InvalidSchedule(string path) => Results.Problem(statusCode: 422,
        extensions: new Dictionary<string, object?>
        {
            ["code"] = "invalid_schedule",
            ["errors"] = new Dictionary<string, string[]> { [path] = ["Horario inválido."] }
        });
}
