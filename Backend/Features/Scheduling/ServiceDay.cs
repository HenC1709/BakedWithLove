using BakedWithLove.Api.Features.Catalog;

namespace BakedWithLove.Api.Features.Scheduling;

public sealed record WeeklyDay(DayOfWeek Weekday, string? Opens = null, string? Closes = null);

public sealed record SpecialDay(string LocalDate, bool Closed, string? Opens = null,
    string? Closes = null, string? MiddayStarts = null, string? AfternoonStarts = null);

public sealed record ServiceState(DateOnly LocalDate, ServiceDay Today, TimeSlot? ActiveSlot,
    DateTimeOffset NextChangeAt)
{
    public bool IsOpen => ActiveSlot.HasValue;
}

/// <summary>Las cuatro horas son nulas en un cierre completo. Una jornada corta puede acabar antes del segundo corte.</summary>
public sealed record ServiceDay(bool IsExceptional, TimeOnly? Opens, TimeOnly? Closes,
    TimeOnly? MiddayStarts, TimeOnly? AfternoonStarts)
{
    internal TimeSlot? SlotAt(TimeOnly time)
    {
        if (Opens is null || time < Opens || time >= Closes) return null;
        if (time < MiddayStarts) return TimeSlot.Morning;
        return time < AfternoonStarts ? TimeSlot.Midday : TimeSlot.Afternoon;
    }

    internal DateTime NextChange(DateOnly date, TimeOnly time)
    {
        if (time < Opens) return date.ToDateTime(Opens.Value);
        if (time < Closes)
        {
            if (time < MiddayStarts && MiddayStarts < Closes) return date.ToDateTime(MiddayStarts.Value);
            if (time < AfternoonStarts && AfternoonStarts < Closes) return date.ToDateTime(AfternoonStarts.Value);
            return date.ToDateTime(Closes.Value);
        }
        return date.AddDays(1).ToDateTime(TimeOnly.MinValue);
    }
}
