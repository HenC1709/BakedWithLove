using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using BakedWithLove.Api.Features.Operations;
using BakedWithLove.Api.Features.Scheduling;
using static System.Text.Json.Serialization.JsonIgnoreCondition;

namespace BakedWithLove.Api.Features.Publishing;

internal sealed partial record DraftDto(Guid DraftId, long DraftVersion, Guid? BaseRevisionId,
    DraftProduct[] Products, DraftSchedule Schedule)
{
    internal static DraftDto From(DraftSnapshot snapshot)
    {
        var schedule = snapshot.Schedule;
        return new(snapshot.Id, snapshot.DraftVersion, snapshot.BaseRevisionId,
            snapshot.Items.Select(DraftProduct.From).ToArray(),
            new(schedule.WeeklyHours, schedule.MiddayStarts.ToString("HH:mm", CultureInfo.InvariantCulture),
                schedule.AfternoonStarts.ToString("HH:mm", CultureInfo.InvariantCulture),
                schedule.SpecialDays.Select(d => new DraftException(d.LocalDate, d.Closed, d.Opens,
                    d.Closes, d.MiddayStarts, d.AfternoonStarts)).ToArray()));
    }
}

internal sealed record DraftProduct(Guid Id, string Name, string Category, string Description, int? PriceCop,
    string[] Slots, string Visibility, Guid? PhotoId, string? Alt,
    [property: JsonIgnore(Condition = WhenWritingNull)] string? InitialAvailability,
    [property: JsonIgnore(Condition = WhenWritingNull)] string? Ingredients,
    [property: JsonIgnore(Condition = WhenWritingNull)] string? Allergens,
    [property: JsonIgnore(Condition = WhenWritingNull)] bool? Vegetarian,
    [property: JsonIgnore(Condition = WhenWritingNull)] bool? Vegan)
{
    private static string Code<T>(T value) where T : struct, Enum =>
        JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    internal static DraftProduct From(DraftItem item)
    {
        var p = item.Product;
        return new(p.ProductId, p.Name, Code(p.Category), p.Description, p.PriceCop,
            p.Slots.Order().Select(Code).ToArray(), Code(item.Visibility), p.PhotoId, p.Alt,
            item.InitialAvailability is { } initial ? Code(initial) : null,
            p.Ingredients, p.Allergens, p.Vegetarian, p.Vegan);
    }
}

internal sealed record DraftSchedule(IReadOnlyList<WeeklyDay> WeeklyHours, string MiddayStarts,
    string AfternoonStarts, DraftException[] Exceptions);

internal sealed record DraftException(string LocalDate, bool Closed,
    [property: JsonIgnore(Condition = WhenWritingNull)] string? Opens,
    [property: JsonIgnore(Condition = WhenWritingNull)] string? Closes,
    [property: JsonIgnore(Condition = WhenWritingNull)] string? MiddayStarts,
    [property: JsonIgnore(Condition = WhenWritingNull)] string? AfternoonStarts);
