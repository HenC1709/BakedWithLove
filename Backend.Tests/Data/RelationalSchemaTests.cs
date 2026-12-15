using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Configurations;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Data;

public sealed class RelationalSchemaTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bwl-schema-");
    private readonly BakedWithLoveDbContext db;
    private readonly Guid revision = Guid.NewGuid();
    private readonly Guid product = Guid.NewGuid();

    public RelationalSchemaTests()
    {
        var options = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(options, Path.Combine(directory.FullName, "schema.db"));
        db = new BakedWithLoveDbContext(options.Options);
        db.Database.OpenConnection();
        // El SQL solo vive en este archivo temporal. No se crea historial de migraciones.
        Execute(db.Database.GenerateCreateScript());
        foreach (var statement in SchemaGuards.Statements()) Execute(statement);
    }

    private void Execute(string sql)
    {
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private void Reject(string sql, int extendedCode = 1811)
    {
        var error = Assert.Throws<SqliteException>(() => Execute(sql));
        Assert.Equal(extendedCode, error.SqliteExtendedErrorCode);
    }

    private static Revision Draft(Guid id) => new()
    {
        Id = id,
        AuthorId = "test",
        CreatedAtUtc = DateTime.UtcNow,
        MiddayStarts = 690,
        AfternoonStarts = 900
    };

    private void AddDraft()
    {
        db.Add(Draft(revision));
        db.Add(new Product(product));
        db.Add(new ProductEntryRow
        {
            RevisionId = revision,
            ProductId = product,
            Name = "Test",
            Description = "Test",
            Category = ProductCategory.Drinks,
            InitialAvailability = StockStatus.SoldOut
        });
        db.Add(new ProductSlot(revision, product, TimeSlot.Morning));
        db.Add(new WeeklyDay(DayOfWeek.Monday)).Property<Guid>("RevisionId").CurrentValue = revision;
        db.Add(new SpecialDay("2026-12-14", false, "09:00", "14:00"))
            .Property<Guid>("RevisionId").CurrentValue = revision;
        db.SaveChanges();
        db.ChangeTracker.Clear();
    }

    [Fact]
    public void SchemaHasOnlyThePlannedIndexesAndRelations()
    {
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT count(*) FROM sqlite_schema WHERE type='table' AND name NOT LIKE 'sqlite_%'";
        Assert.Equal(10L, command.ExecuteScalar());
        command.CommandText = "SELECT count(*) FROM sqlite_schema WHERE type='index' AND sql IS NOT NULL";
        Assert.Equal(8L, command.ExecuteScalar());
        command.CommandText = "SELECT count(*) FROM sqlite_schema WHERE type='trigger'";
        Assert.Equal(20L, command.ExecuteScalar());
        command.CommandText = "PRAGMA foreign_key_check";
        Assert.Null(command.ExecuteScalar());
        Assert.Equal(12, db.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()).Count());
    }

    [Fact]
    public void OnlyTechnicalRowsExistAndStateCannotBeDuplicatedOrRemoved()
    {
        var state = db.Set<SiteState>().Single();
        Assert.Equal(1, state.Id);
        Assert.Null(state.DraftRevisionId);
        Assert.Null(state.PublishedRevisionId);
        Assert.Equal(0, state.Sequence);
        Assert.Equal(3, db.Set<Slot>().Count());
        Assert.Empty(db.Set<Product>());
        Assert.Empty(db.Set<Revision>());
        Reject("INSERT INTO SiteState(Id, Sequence) VALUES(2, 0)");
        Reject("INSERT OR REPLACE INTO SiteState(Id, Sequence) VALUES(1, 99)");
        Reject("UPDATE SiteState SET Id=2", 275);
        Reject("DELETE FROM SiteState");
        Assert.Equal(1, db.Set<SiteState>().Count());
    }

    [Fact]
    public void OnlyOneDraftCanExistAndPointersRespectTheState()
    {
        AddDraft();
        db.Add(Draft(Guid.NewGuid()));
        var failure = Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        Assert.Equal(2067, Assert.IsType<SqliteException>(failure.InnerException).SqliteExtendedErrorCode);
        Reject("UPDATE SiteState SET PublishedRevisionId=(SELECT Id FROM Revisions)");
        Execute("UPDATE SiteState SET DraftRevisionId=(SELECT Id FROM Revisions)");
        Reject("DELETE FROM Revisions", 787);
        db.ChangeTracker.Clear();
        var state = db.Set<SiteState>().Single();
        db.Remove(db.Set<Revision>().Single());
        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        Assert.Equal(revision, state.DraftRevisionId);
    }

    [Fact]
    public void OrphansDuplicatesAndInconsistentValuesAreRejected()
    {
        AddDraft();
        Reject("INSERT INTO ProductSlots SELECT * FROM ProductSlots", 1555);
        Reject("INSERT INTO SpecialDays SELECT * FROM SpecialDays", 1555);
        Reject("UPDATE ProductSlots SET RevisionId='missing'", 787);
        Reject("UPDATE ProductSlots SET Slot='unknown'", 787);
        Reject("UPDATE ProductEntries SET PriceCop=-1", 275);
        Reject("UPDATE ProductEntries SET PriceCop=1.25", 275);
        Reject("UPDATE SpecialDays SET Closed=1", 275);
        Reject("UPDATE SpecialDays SET LocalDate='2026-02-29'", 275);
        Reject("UPDATE WeeklyDays SET Opens=480", 275);
        Reject("UPDATE Revisions SET MiddayStarts=AfternoonStarts", 275);
        Reject("UPDATE SiteState SET Sequence=-1");
    }

    [Fact]
    public void RemovingAnUnreferencedDraftOnlyDeletesItsOwnedRows()
    {
        AddDraft();
        Reject("DELETE FROM Products", 1811);
        Reject("DELETE FROM Slots WHERE Code='Morning'", 1811);
        Execute("DELETE FROM Revisions");
        Assert.Empty(db.Set<ProductEntryRow>());
        Assert.Empty(db.Set<ProductSlot>());
        Assert.Empty(db.Set<WeeklyDay>());
        Assert.Empty(db.Set<SpecialDay>());
        Assert.Single(db.Set<Product>());
    }

    [Fact]
    public void PublishedRowsAreProtectedEvenWhenBypassingChangeTracking()
    {
        AddDraft();
        Execute("UPDATE ProductEntries SET PriceCop=1, InitialAvailability=NULL");
        Execute("UPDATE Revisions SET PublishedAtUtc=CreatedAtUtc");
        Execute("UPDATE SiteState SET PublishedRevisionId=(SELECT Id FROM Revisions)");
        Reject("UPDATE Revisions SET PublishedAtUtc=NULL");
        Reject("DELETE FROM Revisions");
        Reject("""
            INSERT OR REPLACE INTO Revisions (Id, AuthorId, CreatedAtUtc, DraftVersion, MiddayStarts, AfternoonStarts)
            SELECT Id, AuthorId, CreatedAtUtc, DraftVersion, MiddayStarts, AfternoonStarts FROM Revisions
            """);
        Reject("UPDATE ProductEntries SET PriceCop=2");
        Reject("DELETE FROM ProductSlots");
        Reject("INSERT INTO ProductSlots SELECT RevisionId, ProductId, 'Midday' FROM ProductSlots");
        Reject("UPDATE WeeklyDays SET Weekday=2");
        Reject("DELETE FROM SpecialDays");
        var entry = db.Set<ProductEntryRow>().Single();
        entry.Name = "Cambio";
        Assert.Throws<DbUpdateException>(() => db.SaveChanges());
        db.ChangeTracker.Clear();
        Assert.Equal("Test", db.Set<ProductEntryRow>().Single().Name);
    }

    [Fact]
    public void PhotoReferencedByPublishedContentCannotBeReplaced()
    {
        AddDraft();
        db.Add(new Photo(Guid.NewGuid(), "test-key", "webp", 1, 1, 100, true));
        db.SaveChanges();
        Execute("UPDATE ProductEntries SET PhotoId=(SELECT Id FROM Photos), Alt='Test', PriceCop=1, InitialAvailability=NULL");
        Execute("UPDATE Revisions SET PublishedAtUtc=CreatedAtUtc");
        Reject("UPDATE Photos SET StorageKey='changed'");
        Reject("INSERT OR REPLACE INTO Photos SELECT * FROM Photos");
        Reject("DELETE FROM Photos", 787);
    }

    public void Dispose()
    {
        db.Dispose();
        directory.Delete(recursive: true);
    }
}
