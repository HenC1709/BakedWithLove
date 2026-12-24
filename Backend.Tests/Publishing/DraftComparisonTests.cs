using System.Text.Json;
using BakedWithLove.Api.Features.Publishing;

namespace BakedWithLove.Api.Tests.Publishing;

public sealed class DraftComparisonTests
{
    private static DraftProduct Product() => new(Guid.NewGuid(), "Ficha", "drinks", "Texto", 0,
        ["morning", "midday"], "included", null, null, null, null, null, null, null);

    private static DraftDto Revision(params DraftProduct[] products) =>
        new(Guid.NewGuid(), 0, null, products, new([], "11:30", "15:00", []));

    [Fact]
    public void DraftPreviewComparesValuesAndIgnoresRevisionMetadata()
    {
        var product = Product();
        var baseline = Revision(product);
        var draft = Revision(product with { Slots = [.. product.Slots] }) with
        {
            DraftVersion = 9,
            BaseRevisionId = baseline.DraftId
        };
        Assert.Empty(draft.ChangesFrom(baseline));
    }

    [Fact]
    public void DraftPreviewDetectsReorderingWithoutMistakingInsertionsForEdits()
    {
        var a = Product();
        var b = Product();
        var c = Product();
        var baseline = Revision(a, b);
        var inserted = Assert.Single(Revision(c, a, b).ChangesFrom(baseline));
        Assert.Equal($"products[{c.Id}]", inserted.Path);
        Assert.Null(inserted.OldValue);
        Assert.Equal("products", Assert.Single(Revision(b, a).ChangesFrom(baseline)).Path);
    }

    [Fact]
    public void VisibilityComparisonOmitsUnpublishedRetirementEvenDuringReordering()
    {
        var a = Product();
        var b = Product();
        var withdrawn = Product() with { Visibility = "retired", InitialAvailability = "soldOut" };
        var baseline = Revision(a, b);
        var draft = Revision(b, withdrawn, a);
        var change = Assert.Single(draft.ChangesFrom(baseline));
        Assert.Equal("products", change.Path);
        Assert.Equal(new[] { b, a }, Assert.IsType<DraftProduct[]>(change.NewValue));
        Assert.Equal(3, draft.Products.Length);
    }

    [Fact]
    public void DraftPreviewMatchesExceptionsByDateAndDistinguishesRemovedAndInheritedValues()
    {
        var baseline = Revision();
        var closed = new DraftException("2026-12-24", true, null, null, null, null);
        var special = new DraftException("2026-12-25", false, "08:00", "14:00", "12:00", null);
        baseline = baseline with { Schedule = baseline.Schedule with { Exceptions = [closed, special] } };
        var draft = baseline with
        {
            Schedule = baseline.Schedule with { Exceptions = [special with { MiddayStarts = null }] }
        };
        var changes = draft.ChangesFrom(baseline);
        Assert.Equal(2, changes.Count);
        Assert.Equal("schedule.exceptions[2026-12-25].middayStarts", changes[0].Path);
        Assert.Equal("12:00", Assert.IsType<JsonElement>(changes[0].OldValue).GetString());
        Assert.Null(changes[0].NewValue);
        Assert.Equal("schedule.exceptions[2026-12-24]", changes[1].Path);
        Assert.Equal(closed, changes[1].OldValue);
        Assert.Null(changes[1].NewValue);
    }
}
