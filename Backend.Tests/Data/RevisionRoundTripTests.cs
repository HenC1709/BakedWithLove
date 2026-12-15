using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Configurations;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.EntityFrameworkCore;
using Stock = BakedWithLove.Api.Features.Availability.Availability;
using static BakedWithLove.Api.Features.Catalog.TimeSlot;

namespace BakedWithLove.Api.Tests.Data;

public sealed class RevisionRoundTripTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bwl-roundtrip-");
    private readonly DbContextOptions<BakedWithLoveDbContext> options;
    private readonly DateTime created = new(2026, 12, 14, 15, 30, 45, DateTimeKind.Utc);
    private readonly Guid productId = Guid.NewGuid();

    public RevisionRoundTripTests()
    {
        var builder = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(builder, Path.Combine(directory.FullName, "test.db"));
        options = builder.Options;
        using var db = new BakedWithLoveDbContext(options);
        db.Database.OpenConnection();
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = db.Database.GenerateCreateScript();
        command.ExecuteNonQuery();
        foreach (var statement in SchemaGuards.Statements())
        {
            command.CommandText = statement;
            command.ExecuteNonQuery();
        }
    }

    [Fact]
    public void DraftPreservesOrderOptionalFieldsInitialStockAndExactVersion()
    {
        var draft = new MenuDraft();
        var photo = new Photo(Guid.NewGuid(), "test", "webp", 640, 480, 100, true);
        var first = new ProductEntry(productId, "A", "Descripción", ProductCategory.Drinks, 0, [Morning, Afternoon])
        {
            PhotoId = photo.Id,
            Alt = "Foto",
            Ingredients = "Prueba",
            Allergens = "Dato de prueba",
            Vegetarian = true,
            Vegan = false
        };
        var second = new ProductEntry(Guid.NewGuid(), "B", "", ProductCategory.Lunch, null, [Midday]);
        draft.Save(new(first, Visibility.Included, StockStatus.Available), 0, null);
        draft.Save(new(second, Visibility.Included, StockStatus.Available), 1, null);
        draft.Save(new(first, Visibility.Included, StockStatus.SoldOut), 2, null);

        using (var db = new BakedWithLoveDbContext(options))
        {
            db.AddRange(new Product(productId), new Product(second.ProductId), photo);
            db.AddDraft(draft, BusinessSchedule.Regular(), "test", created);
            db.SaveChanges();
        }

        using var reopened = new BakedWithLoveDbContext(options);
        var copy = reopened.ReadDraft(draft.Id);
        Assert.Empty(reopened.ChangeTracker.Entries());
        Assert.Equal(draft.Id, copy.Id);
        Assert.Null(copy.BaseRevisionId);
        Assert.Equal(3, copy.DraftVersion);
        Assert.Equivalent(draft.Items.ToArray(), copy.Items.ToArray(), strict: true);
        Assert.Equal([productId, second.ProductId], copy.Items.Select(i => i.Product.ProductId).ToArray());
        Assert.True(copy.Items.First().Product.Slots.SetEquals([Morning, Afternoon]));
        Assert.Equal(StockStatus.SoldOut, copy.Items.First().InitialAvailability);
        Assert.Null(copy.Items.Last().Product.PriceCop);
        Assert.Empty(reopened.Set<Stock>());
        Assert.Throws<InvalidOperationException>(() => reopened.ReadPublished(draft.Id));
        Assert.Throws<InvalidOperationException>(() => copy.Save(copy.Items.First(), 2, null));
        copy.Save(copy.Items.First(), 3, null);
        Assert.Equal(4, copy.DraftVersion);
    }

    [Fact]
    public void PublishedSnapshotAndRestoredDraftKeepSeparateVersionsAndSources()
    {
        var stock = new Stock(productId, StockStatus.Available);
        stock.Change(StockStatus.SoldOut, 0);
        var product = new ProductEntry(productId, "A", "Test", ProductCategory.Drinks, 1, [Morning]);
        var original = new MenuDraft();
        original.Save(new(product, Visibility.Included, null), 0, stock);
        var source = MenuRevision.Prepare(original, 1, null, new Dictionary<Guid, Stock> { [productId] = stock }).Revision;
        var next = new MenuDraft(source);
        next.Save(new(product, Visibility.Retired, null), 0, stock);

        using (var db = new BakedWithLoveDbContext(options))
        {
            db.AddRange(new Product(productId), stock);
            foreach (var draft in new[] { original, next })
            {
                var row = db.AddDraft(draft, BusinessSchedule.Regular(), "author", created);
                db.SaveChanges();
                row.PublishedAtUtc = created.AddMinutes(1);
                db.SaveChanges();
            }
        }

        Guid restoredId;
        using (var db = new BakedWithLoveDbContext(options))
        {
            var current = db.ReadPublished(next.Id);
            Assert.Empty(current.VisibleProducts());
            Assert.Equal(source.Id, current.BaseRevisionId);
            Assert.Equal(next.DraftVersion, current.DraftVersion);
            Assert.Throws<InvalidOperationException>(() => db.ReadDraft(current.Id));
            var metadata = db.Set<Revision>().Single(r => r.Id == current.Id);
            Assert.Equal("author", metadata.AuthorId);
            Assert.Equal(created, metadata.CreatedAtUtc);
            Assert.Equal(DateTimeKind.Utc, metadata.CreatedAtUtc.Kind);
            Assert.Equal(created.AddMinutes(1), metadata.PublishedAtUtc);
            Assert.Equal(DateTimeKind.Utc, metadata.PublishedAtUtc!.Value.Kind);
            var restored = new MenuDraft(current, db.ReadPublished(source.Id));
            restoredId = restored.Id;
            db.AddDraft(restored, BusinessSchedule.Regular(), "author", created.AddHours(1));
            db.SaveChanges();
        }

        using var reopened = new BakedWithLoveDbContext(options);
        var copy = reopened.ReadDraft(restoredId);
        Assert.Equal(next.Id, copy.BaseRevisionId);
        Assert.Equal(original.Id, copy.RestoredFromId);
        Assert.Equal(0, copy.DraftVersion);
        var item = Assert.Single(copy.Items);
        Assert.Equal(Visibility.Included, item.Visibility);
        Assert.Null(item.InitialAvailability);
        var stored = reopened.Set<Stock>().Single();
        Assert.Equal(productId, stored.ProductId);
        Assert.Equal(StockStatus.SoldOut, stored.Status);
        Assert.Equal(1, stored.StockVersion);
        Assert.Throws<InvalidOperationException>(() => stored.Change(StockStatus.Available, 0));
        stored.Change(StockStatus.Available, 1);
        Assert.Equal(2, stored.StockVersion);
    }

    [Fact]
    public void CalendarRetainsCustomCutsAndPartialOverrides()
    {
        var draft = new MenuDraft();
        var schedule = new BusinessSchedule(BusinessSchedule.Regular().WeeklyHours, "11:47", "15:23",
            [new("2026-12-14", false, "09:00", "14:00"), new("2026-12-15", true),
             new("2026-12-16", false, AfternoonStarts: "16:00")]);
        using (var db = new BakedWithLoveDbContext(options))
        {
            db.AddDraft(draft, schedule, "test", created);
            db.SaveChanges();
        }
        using var reopened = new BakedWithLoveDbContext(options);
        var copy = reopened.ReadSchedule(draft.Id);
        Assert.Equal(schedule.WeeklyHours, copy.WeeklyHours);
        Assert.Equal(schedule.SpecialDays, copy.SpecialDays);
        Assert.Equal(schedule.MiddayStarts, copy.MiddayStarts);
        Assert.Equal(schedule.AfternoonStarts, copy.AfternoonStarts);
        for (var day = 14; day <= 17; day++)
        {
            var clock = new Clock(new DateTimeOffset(2026, 12, day, 15, 45, 0, TimeSpan.FromHours(-5)));
            Assert.Equal(schedule.Evaluate(clock), copy.Evaluate(clock));
        }
    }

    [Theory]
    [InlineData("DELETE FROM ProductSlots")]
    [InlineData("UPDATE ProductEntries SET InitialAvailability = NULL")]
    public void InconsistentDraftIsRejectedOnRead(string corruption)
    {
        var draft = new MenuDraft();
        var product = new ProductEntry(productId, "A", "Test", ProductCategory.Drinks, 1, [Morning]);
        draft.Save(new(product, Visibility.Included, StockStatus.Available), 0, null);
        using (var db = new BakedWithLoveDbContext(options))
        {
            db.Add(new Product(productId));
            db.AddDraft(draft, BusinessSchedule.Regular(), "test", created);
            db.SaveChanges();
            db.Database.OpenConnection();
            using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = corruption;
            Assert.Equal(1, command.ExecuteNonQuery());
        }
        using var reopened = new BakedWithLoveDbContext(options);
        Assert.Throws<ArgumentException>(() => reopened.ReadDraft(draft.Id));
    }

    [Fact]
    public void MissingPriceOnPublishedProductIsRejectedOnRead()
    {
        var draft = new MenuDraft();
        var stock = new Stock(productId, StockStatus.SoldOut);
        var product = new ProductEntry(productId, "A", "Test", ProductCategory.Drinks, null, [Morning]);
        draft.Save(new(product, Visibility.Included, null), 0, stock);
        using (var db = new BakedWithLoveDbContext(options))
        {
            db.AddRange(new Product(productId), stock);
            var row = db.AddDraft(draft, BusinessSchedule.Regular(), "test", created);
            db.SaveChanges();
            row.PublishedAtUtc = created.AddMinutes(1);
            db.SaveChanges();
        }
        using var reopened = new BakedWithLoveDbContext(options);
        Assert.Throws<InvalidOperationException>(() => reopened.ReadPublished(draft.Id));
    }

    private sealed class Clock(DateTimeOffset instant) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => instant.ToUniversalTime();
    }

    public void Dispose() => directory.Delete(recursive: true);
}
