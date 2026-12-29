using System.Text.Json;

namespace BakedWithLove.Api.Features.Publishing;

internal sealed partial record DraftDto
{
    internal object Preview(DraftDto? baseline) => new
    {
        DraftId,
        DraftVersion,
        BaseRevisionId,
        Products,
        Schedule,
        Changes = ChangesFrom(baseline)
    };

    internal sealed record Change(string Path, object? OldValue, object? NewValue);

    internal IReadOnlyList<Change> ChangesFrom(DraftDto? baseline)
    {
        var changes = new List<Change>();
        var previous = baseline?.Products ?? [];
        // SnapshotAsync comprueba que solo las altas sin existencias tienen elección inicial.
        var effective = Products.Where(p => MenuRevision.RetainsEntry(p.Visibility == "included",
            p.InitialAvailability == null)).ToArray();
        var oldIds = previous.Select(p => p.Id).ToHashSet();
        var newIds = effective.Select(p => p.Id).ToHashSet();
        if (!previous.Select(p => p.Id).Where(newIds.Contains)
            .SequenceEqual(effective.Select(p => p.Id).Where(oldIds.Contains)))
            changes.Add(new("products", previous, effective));
        else
            CompareItems(changes, "products", previous, effective, p => p.Id);

        if (baseline == null)
        {
            changes.Add(new("schedule", null, Schedule));
            return changes;
        }

        var old = baseline.Schedule;
        if (old.MiddayStarts != Schedule.MiddayStarts)
            changes.Add(new("schedule.middayStarts", old.MiddayStarts, Schedule.MiddayStarts));
        if (old.AfternoonStarts != Schedule.AfternoonStarts)
            changes.Add(new("schedule.afternoonStarts", old.AfternoonStarts, Schedule.AfternoonStarts));
        CompareItems(changes, "schedule.weeklyHours", old.WeeklyHours, Schedule.WeeklyHours, d => (int)d.Weekday);
        CompareItems(changes, "schedule.exceptions", old.Exceptions, Schedule.Exceptions, d => d.LocalDate);
        return changes;
    }

    private static void CompareItems<T, TKey>(List<Change> changes, string path,
        IReadOnlyList<T> previous, IReadOnlyList<T> current, Func<T, TKey> identity)
        where T : class where TKey : notnull
    {
        var remaining = previous.ToDictionary(identity);
        foreach (var item in current)
        {
            var key = identity(item);
            var itemPath = $"{path}[{key}]";
            if (!remaining.Remove(key, out var prior))
            {
                changes.Add(new(itemPath, null, item));
                continue;
            }

            var before = JsonSerializer.SerializeToElement(prior, JsonSerializerOptions.Web);
            var after = JsonSerializer.SerializeToElement(item, JsonSerializerOptions.Web);
            var fields = before.EnumerateObject().Select(p => p.Name)
                .Union(after.EnumerateObject().Select(p => p.Name), StringComparer.Ordinal)
                .Order(StringComparer.Ordinal);
            foreach (var name in fields)
            {
                JsonElement? oldValue = before.TryGetProperty(name, out var left) ? left : null;
                JsonElement? newValue = after.TryGetProperty(name, out var right) ? right : null;
                if (oldValue.HasValue && newValue.HasValue && JsonElement.DeepEquals(left, right)) continue;
                changes.Add(new($"{itemPath}.{name}", oldValue, newValue));
            }
        }
        foreach (var item in previous)
        {
            var key = identity(item);
            if (remaining.ContainsKey(key)) changes.Add(new($"{path}[{key}]", item, null));
        }
    }
}
