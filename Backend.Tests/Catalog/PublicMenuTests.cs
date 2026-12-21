using System.Text.Json;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.Extensions.Primitives;
using static BakedWithLove.Api.Features.Catalog.TimeSlot;

namespace BakedWithLove.Api.Tests.Catalog;

public sealed class PublicMenuTests
{
    [Fact]
    public void OnlySingleExactSlotOrAbsenceIsAccepted()
    {
        Assert.True(PublicMenuEndpoints.TrySlot(StringValues.Empty, out var absent));
        Assert.Null(absent);
        foreach (var (value, expected) in new[] { ("morning", Morning), ("midday", Midday), ("afternoon", Afternoon) })
        {
            Assert.True(PublicMenuEndpoints.TrySlot(value, out var slot));
            Assert.Equal(expected, slot);
        }
        foreach (var value in new[] { "", "Morning", "1", "midday ", "midday,morning", "night" })
            Assert.False(PublicMenuEndpoints.TrySlot(value, out _));
        Assert.False(PublicMenuEndpoints.TrySlot(new StringValues(["morning", "morning"]), out _));
    }

    private static PublicMenuDto Project(DateTimeOffset instant, TimeSlot? slot = null, BusinessSchedule? schedule = null)
    {
        var first = new ProductEntry(MenuData.First, "A", "Desc", ProductCategory.Drinks, 0, [Midday, Morning])
        {
            Vegetarian = false
        };
        var second = new ProductEntry(MenuData.Second, "B", "Desc", ProductCategory.Lunch, 1, [Midday]);
        var retired = new ProductEntry(Guid.NewGuid(), "Hidden", "Desc", ProductCategory.Lunch, 1, [Morning]);
        var draft = new MenuDraft(Guid.NewGuid(), null, null, 1,
            [new(first, Visibility.Included, null), new(second, Visibility.Included, null), new(retired, Visibility.Retired, null)]);
        return PublicMenuDto.Create(MenuRevision.Rehydrate(draft), 17, instant, schedule ?? BusinessSchedule.Regular(),
            new Dictionary<Guid, StockStatus> { [MenuData.First] = StockStatus.SoldOut, [MenuData.Second] = StockStatus.Available }, slot);
    }

    [Fact]
    public void SelectionKeepsOrderAndAllSlotsWithoutRetiredEntries()
    {
        var now = new MenuClock().Instant;
        Assert.Equal([MenuData.First, MenuData.Second], Project(now, Midday).Products.Select(p => p.Id).ToArray());
        var single = Assert.Single(Project(now, Morning).Products);
        Assert.Equal(["morning", "midday"], single.Slots);
        Assert.Equal("soldOut", single.Availability);
        Assert.Empty(Project(now, Afternoon).Categories);
    }

    [Theory]
    [InlineData("07:59:59", null, "15T13:00")]
    [InlineData("08:00:00", "morning", "15T16:30")]
    [InlineData("08:00:01", "morning", "15T16:30")]
    [InlineData("11:29:59", "morning", "15T16:30")]
    [InlineData("11:30:00", "midday", "15T20:00")]
    [InlineData("11:30:01", "midday", "15T20:00")]
    [InlineData("14:59:59", "midday", "15T20:00")]
    [InlineData("15:00:00", "afternoon", "16T00:00")]
    [InlineData("15:00:01", "afternoon", "16T00:00")]
    [InlineData("18:59:59", "afternoon", "16T00:00")]
    [InlineData("19:00:00", null, "16T05:00")]
    [InlineData("19:00:01", null, "16T05:00")]
    public void ServiceBoundaries(string time, string? slot, string next)
    {
        var menu = Project(DateTimeOffset.Parse($"2026-12-15T{time}-05:00"));
        Assert.Equal(slot, menu.Service.ActiveSlot);
        Assert.Equal(slot != null, menu.Service.IsOpen);
        Assert.Equal("08:00", menu.Service.Today.Opens);
        Assert.Equal(DateTimeOffset.Parse($"2026-12-{next}:00Z").UtcDateTime, menu.Service.NextChangeAt);
    }

    [Fact]
    public void ExceptionsReplaceTodayWithoutChangingWeek()
    {
        var schedule = BusinessSchedule.Regular([
            new("2026-12-14", false, "09:00", "14:00"),
            new("2026-12-15", true),
            new("2026-12-16", false, AfternoonStarts: "16:00")
        ]);
        var shortDay = Project(DateTimeOffset.Parse("2026-12-14T12:00-05:00"), schedule: schedule).Service;
        Assert.Null(shortDay.WeeklyHours[1].Opens);
        Assert.Equal("midday", shortDay.ActiveSlot);
        Assert.Equal(DateTimeOffset.Parse("2026-12-14T19:00Z").UtcDateTime, shortDay.NextChangeAt);
        var closed = Project(new MenuClock().Instant, schedule: schedule).Service;
        Assert.Equal(new MenuDay(true, null, null, null, null), closed.Today);
        Assert.False(closed.IsOpen);
        var special = Project(DateTimeOffset.Parse("2026-12-16T15:30-05:00"), schedule: schedule).Service;
        Assert.Equal(new MenuDay(true, "08:00", "19:00", "11:30", "16:00"), special.Today);
        Assert.Equal("midday", special.ActiveSlot);
        Assert.Equal(DateTimeOffset.Parse("2026-12-16T21:00Z").UtcDateTime, special.NextChangeAt);
    }

    [Fact]
    public void MidnightChangesLocalYearWithoutChangingSequence()
    {
        var midnight = DateTimeOffset.Parse("2027-01-01T05:00:00Z");
        var before = Project(midnight.AddTicks(-1));
        var after = Project(midnight);
        Assert.Equal(new DateOnly(2026, 12, 31), before.Service.LocalDate);
        Assert.Equal(midnight.UtcDateTime, before.Service.NextChangeAt);
        Assert.Equal(new DateOnly(2027, 1, 1), after.Service.LocalDate);
        Assert.Equal(before.Sequence, after.Sequence);
    }

    [Fact]
    public void ContractRetainsZeroFalseAndRequiredNull()
    {
        var product = JsonSerializer.SerializeToElement(Project(new MenuClock().Instant).Products[0], JsonSerializerOptions.Web);
        Assert.Equal(0, product.GetProperty("priceCop").GetInt32());
        Assert.False(product.GetProperty("vegetarian").GetBoolean());
        Assert.Equal(JsonValueKind.Null, product.GetProperty("photo").ValueKind);
        foreach (var field in new[] { "ingredients", "allergens", "vegan", "initialAvailability", "stockVersion" })
            Assert.False(product.TryGetProperty(field, out _));
    }
}
