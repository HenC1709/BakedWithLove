using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Publishing;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Publishing;

public class MenuRevisionTests
{
    private readonly Dictionary<Guid, Stock> stock = [];
    private readonly ProductEntry product = new(Guid.NewGuid(), "A", "Prueba", ProductCategory.Drinks,
        1, Enum.GetValues<TimeSlot>());

    private MenuRevision FirstRevision()
    {
        var draft = new MenuDraft();
        draft.Save(new(product, Visibility.Included, StockStatus.SoldOut), 0, null);
        var result = MenuRevision.Prepare(draft, 1, null, stock);
        var item = Assert.Single(result.NewStock);
        stock.Add(item.ProductId, item);
        return result.Revision;
    }

    [Fact]
    public void InitialStockIsExplicitAndNeverCopiedIntoSubsequentDrafts()
    {
        var draft = new MenuDraft();
        Assert.Throws<ArgumentException>(() => draft.Save(new(product, Visibility.Included, null), 0, null));
        Assert.Empty(draft.Items);
        var revision = FirstRevision();
        Assert.Equal(StockStatus.SoldOut, stock[product.ProductId].Status);
        foreach (var slot in Enum.GetValues<TimeSlot>())
            Assert.Same(product, Assert.Single(revision.VisibleProducts(slot)));
        Assert.Single(revision.VisibleProducts());
        var next = new MenuDraft(revision);
        Assert.Null(Assert.Single(next.Items).InitialAvailability);
        Assert.Throws<ArgumentException>(() => next.Save(
            new(product, Visibility.Included, StockStatus.Available), 0, stock[product.ProductId]));
    }

    [Fact]
    public void StockChangesDoNotTouchPriceDraftOrReactivateOnRestore()
    {
        var original = FirstRevision();
        var draft = new MenuDraft(original);
        var changed = new ProductEntry(product.ProductId, "A", "Actualizado", product.Category, 2, [TimeSlot.Midday]);
        var current = stock[product.ProductId];
        draft.Save(new(changed, Visibility.Included, null), 0, current);
        current.Change(StockStatus.Available, 0);
        Assert.Equal(1, draft.DraftVersion);
        Assert.Equal(1, Assert.Single(original.VisibleProducts()).PriceCop);
        var (updated, additions) = MenuRevision.Prepare(draft, 1, original.Id, stock);
        Assert.Empty(additions);
        Assert.Equal(2, Assert.Single(updated.VisibleProducts()).PriceCop);
        Assert.Empty(updated.VisibleProducts(TimeSlot.Morning));
        Assert.Equal(StockStatus.Available, current.Status);

        current.Change(StockStatus.SoldOut, 1);
        var restore = new MenuDraft(updated, original);
        var restored = MenuRevision.Prepare(restore, 0, updated.Id, stock);
        Assert.Empty(restored.NewStock);
        Assert.Equal(StockStatus.SoldOut, current.Status);
        Assert.Equal(1, Assert.Single(restored.Revision.VisibleProducts()).PriceCop);
    }

    [Fact]
    public void RetirementOnlyAffectsTheNewRevision()
    {
        var original = FirstRevision();
        var draft = new MenuDraft(original);
        draft.Save(new(product, Visibility.Retired, null), 0, stock[product.ProductId]);
        Assert.Single(original.VisibleProducts());
        var next = MenuRevision.Prepare(draft, 1, original.Id, stock).Revision;
        Assert.Empty(next.VisibleProducts());
        Assert.Single(next.Entries);
        Assert.Single(stock);
    }

    [Fact]
    public void VisibilityPreparationOmitsRetiredNewItemWithoutChangingDraft()
    {
        var original = FirstRevision();
        var draft = new MenuDraft(original);
        var pending = new ProductEntry(Guid.NewGuid(), "B", "Prueba", product.Category, null, [TimeSlot.Morning]);
        draft.Save(new(pending, Visibility.Retired, StockStatus.SoldOut), 0, null);
        var prepared = MenuRevision.Prepare(draft, 1, original.Id, stock);
        Assert.Empty(prepared.NewStock);
        Assert.Equal(product.ProductId, Assert.Single(prepared.Revision.Entries).Product.ProductId);
        Assert.Equal(StockStatus.SoldOut, draft.Items.Single(i => i.Product == pending).InitialAvailability);
        Assert.Equal(1, draft.DraftVersion);
    }

    [Fact]
    public void RejectsStaleWritesAndReviewsWithoutChangingState()
    {
        var revision = FirstRevision();
        var draft = new MenuDraft(revision);
        var item = stock[product.ProductId];
        Assert.Throws<InvalidOperationException>(() => item.Change(StockStatus.Available, 99));
        Assert.Throws<InvalidOperationException>(() => draft.Save(new(product, Visibility.Retired, null), 99, item));
        Assert.Throws<InvalidOperationException>(() => MenuRevision.Prepare(draft, 1, revision.Id, stock));
        Assert.Throws<InvalidOperationException>(() => MenuRevision.Prepare(draft, 0, Guid.NewGuid(), stock));
        Assert.Equal(0, draft.DraftVersion);
        Assert.Equal(0, item.StockVersion);
        Assert.Equal(StockStatus.SoldOut, item.Status);
    }

    [Fact]
    public void InvalidDraftCannotCreatePartialStock()
    {
        var draft = new MenuDraft();
        draft.Save(new(product, Visibility.Included, StockStatus.Available), 0, null);
        var incomplete = new ProductEntry(Guid.NewGuid(), "B", "Prueba", product.Category, null, [TimeSlot.Morning]);
        draft.Save(new(incomplete, Visibility.Included, StockStatus.SoldOut), 1, null);
        Assert.Throws<InvalidOperationException>(() => MenuRevision.Prepare(draft, 2, null, stock));
        Assert.Empty(stock);
        Assert.Equal(2, draft.Items.Count);
    }
}
