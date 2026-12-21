using System.Text.Json;
using System.Text.Json.Serialization;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using static System.Text.Json.Serialization.JsonIgnoreCondition;

namespace BakedWithLove.Api.Features.Catalog;

internal sealed record PublicMenuDto(Guid RevisionId, long Sequence, DateTime AsOf,
    MenuService Service, MenuCategory[] Categories, MenuProduct[] Products)
{
    private static readonly MenuCategory[] CategoriesInOrder =
    [
        new("breakfast", "Desayunos"),
        new("morningDesserts", "Postres matutinos"),
        new("lunch", "Almuerzos gourmet"),
        new("afternoonDesserts", "Postres de tarde"),
        new("drinks", "Bebidas")
    ];

    private static string Code<T>(T value) where T : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    public static PublicMenuDto Create(MenuRevision revision, long sequence, DateTimeOffset instant,
        BusinessSchedule schedule, IReadOnlyDictionary<Guid, StockStatus> stock, TimeSlot? slot)
    {
        var state = schedule.Evaluate(instant);
        var day = state.Today;
        var today = new MenuDay(day.IsExceptional, Format(day.Opens), Format(day.Closes),
            Format(day.MiddayStarts), Format(day.AfternoonStarts));
        var service = new MenuService("America/Bogota", state.LocalDate, state.IsOpen,
            state.ActiveSlot is { } active ? Code(active) : null, state.NextChangeAt.UtcDateTime, today,
            schedule.WeeklyHours.OrderBy(d => d.Weekday).ToArray());
        var products = revision.VisibleProducts(slot).Select(p => new MenuProduct(
            p.ProductId, p.Name, Code(p.Category), p.Description, p.PriceCop!.Value,
            p.Slots.Order().Select(Code).ToArray(), Code(stock[p.ProductId]),
            p.PhotoId is Guid id ? new MenuPhoto(id, p.Alt!, $"/api/photos/{id}/thumbnail", $"/api/photos/{id}/full") : null,
            p.Ingredients, p.Allergens, p.Vegetarian, p.Vegan)).ToArray();
        var categories = CategoriesInOrder.Where(c => products.Any(p => p.Category == c.Id)).ToArray();
        return new(revision.Id, sequence, instant.UtcDateTime, service, categories, products);
    }

    private static string? Format(TimeOnly? time) =>
        time?.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}

internal sealed record MenuService(string TimeZone, DateOnly LocalDate, bool IsOpen, string? ActiveSlot,
    DateTime NextChangeAt, MenuDay Today, WeeklyDay[] WeeklyHours);
internal sealed record MenuDay(bool IsExceptional, string? Opens, string? Closes,
    string? MiddayStarts, string? AfternoonStarts);
internal sealed record MenuCategory(string Id, string Name);
internal sealed record MenuPhoto(Guid Id, string Alt, string ThumbnailUrl, string FullUrl);
internal sealed record MenuProduct(Guid Id, string Name, string Category, string Description, int PriceCop,
    string[] Slots, string Availability, MenuPhoto? Photo,
    [property: JsonIgnore(Condition = WhenWritingNull)] string? Ingredients,
    [property: JsonIgnore(Condition = WhenWritingNull)] string? Allergens,
    [property: JsonIgnore(Condition = WhenWritingNull)] bool? Vegetarian,
    [property: JsonIgnore(Condition = WhenWritingNull)] bool? Vegan);
