using System.Globalization;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Scheduling;
using static BakedWithLove.Api.Features.Catalog.TimeSlot;

namespace BakedWithLove.Api.Tests.Scheduling;

public class BusinessScheduleTests
{
    private sealed class Clock(DateTimeOffset instant) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instant.ToUniversalTime();
    }

    private static Clock At(string instant) => new(DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture));

    [Theory]
    [InlineData("14T12:00", null)]
    [InlineData("15T07:59", null)]
    [InlineData("15T08:00", Morning)]
    [InlineData("15T11:29", Morning)]
    [InlineData("15T11:30", Midday)]
    [InlineData("15T14:59", Midday)]
    [InlineData("15T15:00", Afternoon)]
    [InlineData("15T18:59", Afternoon)]
    [InlineData("15T19:00", null)]
    [InlineData("16T19:00", null)]
    [InlineData("17T19:00", null)]
    [InlineData("18T19:59", Afternoon)]
    [InlineData("18T20:00", null)]
    [InlineData("19T19:59", Afternoon)]
    [InlineData("19T20:00", null)]
    [InlineData("20T08:59", null)]
    [InlineData("20T09:00", Morning)]
    [InlineData("20T17:59", Afternoon)]
    [InlineData("20T18:00", null)]
    public void RegularWeek(string dateTime, TimeSlot? expected)
    {
        var state = BusinessSchedule.Regular().Evaluate(At($"2026-12-{dateTime}:00-05:00"));
        Assert.Equal(expected, state.ActiveSlot);
        Assert.Equal(expected.HasValue, state.IsOpen);
        Assert.False(state.Today.IsExceptional);
    }

    [Theory]
    [InlineData("14T08:59", null, "14T14:00", true)]
    [InlineData("14T09:00", Morning, "14T16:30", true)]
    [InlineData("14T13:59", Midday, "14T19:00", true)]
    [InlineData("14T14:00", null, "15T05:00", true)]
    [InlineData("15T10:00", null, "16T05:00", true)]
    [InlineData("16T15:30", Midday, "16T21:00", true)]
    [InlineData("16T16:00", Afternoon, "17T00:00", true)]
    [InlineData("17T15:00", Afternoon, "18T00:00", false)]
    public void ContractExamples(string local, TimeSlot? slot, string utc, bool special)
    {
        var calendar = BusinessSchedule.Regular([
            new("2026-12-14", false, "09:00", "14:00"),
            new("2026-12-15", true),
            new("2026-12-16", false, AfternoonStarts: "16:00")
        ]);
        var state = calendar.Evaluate(At($"2026-12-{local}:00-05:00"));
        Assert.Equal(slot, state.ActiveSlot);
        Assert.Equal(special, state.Today.IsExceptional);
        Assert.Equal(At($"2026-12-{utc}:00Z").GetUtcNow(), state.NextChangeAt);
        Assert.Equal(TimeSpan.Zero, state.NextChangeAt.Offset);
    }

    [Fact]
    public void YearChangesAtBogotaMidnight()
    {
        var calendar = BusinessSchedule.Regular([
            new("2026-12-31", true), new("2027-01-01", false, "00:00", "12:00")
        ]);
        var before = calendar.Evaluate(At("2027-01-01T04:59:59Z"));
        Assert.Equal(new DateOnly(2026, 12, 31), before.LocalDate);
        Assert.Null(before.Today.Opens);
        Assert.Null(before.ActiveSlot);
        var after = calendar.Evaluate(new Clock(before.NextChangeAt));
        Assert.Equal(new DateOnly(2027, 1, 1), after.LocalDate);
        Assert.Equal(Morning, after.ActiveSlot);
    }

    [Fact]
    public void CustomCutsNeverOverrideClosingOrLeakIntoTomorrow()
    {
        var calendar = BusinessSchedule.Regular([new("2026-12-14", false, "10:00", "16:00", "12:00", "16:00")]);
        Assert.Equal(Morning, calendar.Evaluate(At("2026-12-14T11:30-05:00")).ActiveSlot);
        Assert.Equal(Midday, calendar.Evaluate(At("2026-12-14T15:30-05:00")).ActiveSlot);
        Assert.Null(calendar.Evaluate(At("2026-12-14T16:00-05:00")).ActiveSlot);
        Assert.Equal(Afternoon, calendar.Evaluate(At("2026-12-15T15:30-05:00")).ActiveSlot);
    }
}
