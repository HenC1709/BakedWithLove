using BakedWithLove.Api.Features.Catalog;
using static BakedWithLove.Api.Features.Catalog.TimeSlot;

namespace BakedWithLove.Api.Tests.Catalog;

public class ProductEntryTests
{
    private static ProductEntry Entry(params TimeSlot[] slots) =>
        new(Guid.NewGuid(), "Prueba", "Sintético", ProductCategory.Drinks, 1, slots);

    [Fact]
    public void MultipleSlotsShareOneProductAndCannotBeChangedByTheCaller()
    {
        TimeSlot[] slots = [Morning, Afternoon];
        var entry = Entry(slots);
        slots[0] = Midday;
        Assert.True(entry.Slots.SetEquals([Morning, Afternoon]));
        Assert.Null(entry.Allergens);
        Assert.Null(entry.Vegan);
        entry.ValidateForPublication();
    }

    [Fact]
    public void SyntheticMenuMatchesTheAgreedDistribution()
    {
        var entries = Enumerable.Range(0, 8).Select(_ => Entry(Morning, Midday, Afternoon))
            .Concat(Enumerable.Range(0, 4).Select(_ => Entry(Morning, Afternoon)))
            .Append(Entry(Midday, Afternoon)).ToArray();
        Assert.Equal(13, entries.Select(p => p.ProductId).Distinct().Count());
        Assert.Equal(34, entries.Sum(p => p.Slots.Count));
        Assert.Equal([12, 9, 13], Enum.GetValues<TimeSlot>()
            .Select(slot => entries.Count(p => p.Slots.Contains(slot))).ToArray());
    }

    [Fact]
    public void RejectsInvalidAssignments()
    {
        Assert.Throws<ArgumentException>(() => Entry());
        Assert.Throws<ArgumentException>(() => Entry(Morning, Morning));
        Assert.Throws<ArgumentException>(() => Entry((TimeSlot)99));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ProductEntry(Guid.NewGuid(), "A", "B", (ProductCategory)99, 1, [Morning]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ProductEntry(Guid.NewGuid(), "A", "B", ProductCategory.Lunch, -1, [Morning]));
    }

    [Theory]
    [InlineData(" ", "B", 1)]
    [InlineData("A", " ", 1)]
    [InlineData("A", "B", null)]
    public void IncompleteDraftCannotBePublished(string name, string description, int? price)
    {
        var entry = new ProductEntry(Guid.NewGuid(), name, description, ProductCategory.Lunch, price, [Midday]);
        Assert.Equal(price, entry.PriceCop);
        Assert.Throws<InvalidOperationException>(entry.ValidateForPublication);
    }
}
