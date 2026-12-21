using System.Globalization;

namespace BakedWithLove.Api.Features.Scheduling;

/// <summary>Valida la semana y todas las excepciones antes de exponer un calendario utilizable.</summary>
public sealed class BusinessSchedule
{
    private static readonly TimeZoneInfo Bogota = TimeZoneInfo.FindSystemTimeZoneById("America/Bogota");
    private readonly Dictionary<DayOfWeek, ServiceDay> week = [];
    private readonly Dictionary<DateOnly, ServiceDay> exceptions = [];

    // Conservar los campos heredados como nulos permite recalcularlos si cambia la semana.
    public IReadOnlyList<WeeklyDay> WeeklyHours { get; }
    public IReadOnlyList<SpecialDay> SpecialDays { get; }
    public TimeOnly MiddayStarts { get; }
    public TimeOnly AfternoonStarts { get; }

    public BusinessSchedule(IEnumerable<WeeklyDay> weeklyHours, string middayStarts,
        string afternoonStarts, IEnumerable<SpecialDay> specialDays)
    {
        MiddayStarts = ParseTime(middayStarts);
        AfternoonStarts = ParseTime(afternoonStarts);
        if (MiddayStarts >= AfternoonStarts) throw new ArgumentException("Cortes desordenados.");

        WeeklyHours = Array.AsReadOnly(weeklyHours.ToArray());
        SpecialDays = Array.AsReadOnly(specialDays.ToArray());
        foreach (var day in WeeklyHours)
        {
            if (!Enum.IsDefined(day.Weekday) || week.ContainsKey(day.Weekday))
                throw new ArgumentException("Día semanal inválido o repetido.", nameof(weeklyHours));
            week.Add(day.Weekday, day.Opens is null && day.Closes is null
                ? new ServiceDay(false, null, null, null, null)
                : OpenDay(false, ParseTime(day.Opens), ParseTime(day.Closes), MiddayStarts, AfternoonStarts));
        }
        if (week.Count != 7) throw new ArgumentException("La semana debe incluir siete días.", nameof(weeklyHours));

        var index = 0;
        foreach (var day in SpecialDays)
        {
            var path = $"exceptions[{index}]";
            if (!DateOnly.TryParseExact(day.LocalDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) || exceptions.ContainsKey(date))
                throw new ArgumentException("Fecha inválida o repetida.", path + ".localDate");

            var usual = week[date.DayOfWeek];
            var hasHours = day.Opens is not null || day.Closes is not null;
            var hasChanges = hasHours || day.MiddayStarts is not null || day.AfternoonStarts is not null;
            if (day.Closed ? hasChanges : !hasChanges)
                throw new ArgumentException("Cierre con horas o excepción sin cambios.", path);

            ServiceDay resolved;
            if (day.Closed)
                resolved = new ServiceDay(true, null, null, null, null);
            else
            {
                if (!hasHours && usual.Opens is null)
                    throw new ArgumentException("Abrir un día cerrado requiere ambas horas.", path);
                resolved = OpenDay(true,
                    hasHours ? ParseTime(day.Opens) : usual.Opens!.Value,
                    hasHours ? ParseTime(day.Closes) : usual.Closes!.Value,
                    day.MiddayStarts is null ? MiddayStarts : ParseTime(day.MiddayStarts),
                    day.AfternoonStarts is null ? AfternoonStarts : ParseTime(day.AfternoonStarts));
            }
            exceptions.Add(date, resolved);
            index++;
        }
    }

    public static BusinessSchedule Regular(IEnumerable<SpecialDay>? exceptions = null) => new(
        [
            new(DayOfWeek.Sunday, "09:00", "18:00"),
            new(DayOfWeek.Monday),
            new(DayOfWeek.Tuesday, "08:00", "19:00"),
            new(DayOfWeek.Wednesday, "08:00", "19:00"),
            new(DayOfWeek.Thursday, "08:00", "19:00"),
            new(DayOfWeek.Friday, "08:00", "20:00"),
            new(DayOfWeek.Saturday, "08:00", "20:00")
        ], "11:30", "15:00", exceptions ?? []);

    public ServiceState Evaluate(TimeProvider clock) => Evaluate(clock.GetUtcNow());

    public ServiceState Evaluate(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, Bogota);
        var date = DateOnly.FromDateTime(local.DateTime);
        var time = TimeOnly.FromDateTime(local.DateTime);
        var today = exceptions.GetValueOrDefault(date, week[date.DayOfWeek]);
        var nextUtc = TimeZoneInfo.ConvertTimeToUtc(today.NextChange(date, time), Bogota);
        return new ServiceState(date, today, today.SlotAt(time), nextUtc);
    }

    private static ServiceDay OpenDay(bool special, TimeOnly start, TimeOnly end,
        TimeOnly midday, TimeOnly afternoon)
    {
        if (start >= end || midday >= afternoon)
            throw new ArgumentException("Apertura, cierre o cortes fuera de orden.");
        return new ServiceDay(special, start, end, midday, afternoon);
    }

    private static TimeOnly ParseTime(string? value) =>
        TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time : throw new ArgumentException("Se requiere una hora válida HH:mm.");
}
