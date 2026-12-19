using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace BakedWithLove.Api.Tests.Data;

public sealed class RelationalSchemaTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bwl-schema-");
    private readonly BakedWithLoveDbContext db;
    private readonly ITestOutputHelper output;
    private readonly Guid revision = Guid.NewGuid();
    private readonly Guid product = Guid.NewGuid();

    public RelationalSchemaTests(ITestOutputHelper output)
    {
        this.output = output;
        var options = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(options, Path.Combine(directory.FullName, "schema.db"));
        db = new BakedWithLoveDbContext(options.Options);
        db.Database.Migrate(CatalogSchema.Initial);
        db.Database.OpenConnection();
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
        command.CommandText = """
            SELECT count(*) FROM sqlite_schema WHERE type='table' AND name NOT GLOB 'sqlite_*'
            AND name NOT IN ('__EFMigrationsHistory', '__EFMigrationsLock')
            """;
        Assert.Equal(10L, command.ExecuteScalar());
        command.CommandText = "SELECT count(*) FROM sqlite_schema WHERE type='index' AND sql IS NOT NULL";
        Assert.Equal(8L, command.ExecuteScalar());
        command.CommandText = "SELECT count(*) FROM sqlite_schema WHERE type='trigger'";
        Assert.Equal(20L, command.ExecuteScalar());
        command.CommandText = "PRAGMA foreign_key_check";
        Assert.Null(command.ExecuteScalar());
        Assert.Equal(12, CatalogSchema.InitialModel(db).Tables.Sum(table => table.ForeignKeyConstraints.Count()));
    }

    [Fact]
    public void MigratedDeleteRulesMatchEveryModelRelationship()
    {
        var expected = CatalogSchema.InitialModel(db).Tables.SelectMany(table =>
            table.ForeignKeyConstraints.SelectMany(fk => fk.Columns.Select((column, position) =>
                $"{table.Name}.{column.Name}->{fk.PrincipalTable.Name}.{fk.PrincipalColumns[position].Name}:{fk.OnDeleteAction}")));
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            SELECT s.name, f."from", f."table", f."to", f.on_delete
            FROM sqlite_schema s JOIN pragma_foreign_key_list(s.name) f WHERE s.type = 'table'
            """;
        using var reader = command.ExecuteReader();
        var actual = new List<string>();
        while (reader.Read())
        {
            var rule = reader.GetString(4).Replace(" ", "");
            actual.Add($"{reader[0]}.{reader[1]}->{reader[2]}.{reader[3]}:{rule}");
        }
        var comparer = StringComparer.OrdinalIgnoreCase;
        Assert.Equal(expected.Order(comparer), actual.Order(comparer), comparer);
    }

    [Fact]
    public void CatalogQueriesUseThePlannedIndexes()
    {
        var queries = new Dictionary<string, string>
        {
            ["IX_Revisions_DraftKey"] = "SELECT Id FROM Revisions WHERE DraftKey = 1",
            ["IX_Revisions_PublishedAtUtc"] = "SELECT Id FROM Revisions WHERE PublishedAtUtc < $key",
            ["IX_Revisions_BaseRevisionId"] = "SELECT Id FROM Revisions WHERE BaseRevisionId = $key",
            ["IX_Revisions_RestoredFromId"] = "SELECT Id FROM Revisions WHERE RestoredFromId = $key",
            ["IX_ProductEntries_ProductId"] = "SELECT RevisionId FROM ProductEntries WHERE ProductId = $key",
            ["IX_ProductEntries_PhotoId"] = "SELECT RevisionId FROM ProductEntries WHERE PhotoId = $key",
            ["IX_ProductSlots_Slot_RevisionId"] = "SELECT RevisionId FROM ProductSlots WHERE Slot = 'Morning'",
            ["IX_Photos_StorageKey"] = "SELECT Id FROM Photos WHERE StorageKey = $key"
        };
        string Plan(string query)
        {
            using var command = ((SqliteConnection)db.Database.GetDbConnection()).CreateCommand();
            command.CommandText = "EXPLAIN QUERY PLAN " + query;
            if (query.Contains("$key")) command.Parameters.AddWithValue("$key", revision);
            using var reader = command.ExecuteReader();
            Assert.True(reader.Read());
            output.WriteLine(reader.GetString(3));
            return reader.GetString(3);
        }

        foreach (var (index, query) in queries)
            Assert.Contains(index, Plan(query));

        var slots = Plan("SELECT ProductId FROM ProductSlots WHERE Slot = 'Morning' AND RevisionId = $key");
        Assert.StartsWith("SEARCH ProductSlots", slots);
        Assert.Contains("RevisionId=?", slots);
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
