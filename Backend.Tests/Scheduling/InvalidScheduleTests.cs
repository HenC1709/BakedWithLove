using BakedWithLove.Api.Features.Scheduling;

namespace BakedWithLove.Api.Tests.Scheduling;

public class InvalidScheduleTests
{
    [Theory]
    [InlineData("2026-02-29", true, null, null, null, null)]
    [InlineData("2026-12-15", true, "08:00", "18:00", null, null)]
    [InlineData("2026-12-15", true, null, null, "12:00", null)]
    [InlineData("2026-12-15", false, null, null, null, null)]
    [InlineData("2026-12-14", false, null, null, "12:00", null)]
    [InlineData("2026-12-15", false, "08:00", null, null, null)]
    [InlineData("2026-12-15", false, null, "18:00", null, null)]
    [InlineData("2026-12-15", false, "08:00", "08:00", null, null)]
    [InlineData("2026-12-15", false, "20:00", "10:00", null, null)]
    [InlineData("2026-12-15", false, "8:00", "20:00", null, null)]
    [InlineData("2026-12-15", false, "08:00", "24:00", null, null)]
    [InlineData("2026-12-15", false, null, null, "11:60", null)]
    [InlineData("2026-12-15", false, null, null, "15:00", null)]
    [InlineData("2026-12-15", false, null, null, "16:00", "15:00")]
    public void RejectsInvalidExceptions(string date, bool closed, string? opens, string? closes,
        string? midday, string? afternoon)
    {
        Assert.Throws<ArgumentException>(() =>
            BusinessSchedule.Regular([new(date, closed, opens, closes, midday, afternoon)]));
    }

    [Fact]
    public void DuplicateDateReportsPositionInsteadOfOverwriting()
    {
        var error = Assert.Throws<ArgumentException>(() => BusinessSchedule.Regular([
            new("2026-12-15", true), new("2026-12-15", false, "08:00", "14:00")
        ]));
        Assert.Equal("exceptions[1].localDate", error.ParamName);
    }

    [Fact]
    public void WeekRequiresSevenDistinctDaysAndOrderedCuts()
    {
        var days = Enum.GetValues<DayOfWeek>().Select(d => new WeeklyDay(d)).ToArray();
        Assert.Throws<ArgumentException>(() => new BusinessSchedule(days[..6], "11:30", "15:00", []));
        Assert.Throws<ArgumentException>(() => new BusinessSchedule([.. days, days[0]], "11:30", "15:00", []));
        Assert.Throws<ArgumentException>(() => new BusinessSchedule(days, "15:00", "15:00", []));
        days[0] = new WeeklyDay(DayOfWeek.Sunday, "09:00");
        Assert.Throws<ArgumentException>(() => new BusinessSchedule(days, "11:30", "15:00", []));
    }
}
