using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Configurations;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using static BakedWithLove.Api.Tests.Data.CatalogSchema;

namespace BakedWithLove.Api.Tests.Data;

public sealed class MigrationTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bwl-migration-");
    private readonly DbContextOptions<BakedWithLoveDbContext> options;

    public MigrationTests()
    {
        var builder = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(builder, Path.Combine(directory.FullName, "migration.db"));
        options = builder.Options;
    }

    private BakedWithLoveDbContext OpenInitial()
    {
        var db = new BakedWithLoveDbContext(options);
        db.Database.Migrate(Initial);
        db.Database.OpenConnection();
        return db;
    }

    private static object? Scalar(BakedWithLoveDbContext db, string sql)
    {
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        return command.ExecuteScalar();
    }

    private static void CheckIntegrity(BakedWithLoveDbContext db)
    {
        Assert.Equal("ok", Scalar(db, "PRAGMA integrity_check"));
        Assert.Null(Scalar(db, "PRAGMA foreign_key_check"));
        Assert.Equal(1L, Scalar(db, "PRAGMA foreign_keys"));
        Assert.Equal("wal", Scalar(db, "PRAGMA journal_mode"));
        Assert.Equal(2L, Scalar(db, "PRAGMA synchronous"));
    }

    [Fact]
    public void InitialSchemaContainsOnlyExpectedObjectsAndTechnicalSeeds()
    {
        using var db = OpenInitial();
        Assert.Equal(Initial, Assert.Single(db.Database.GetAppliedMigrations()));
        Assert.Equal(10L, Scalar(db, """
            SELECT count(*) FROM sqlite_schema WHERE type='table'
            AND name NOT GLOB 'sqlite_*' AND name NOT GLOB '__EF*'
            """));
        Assert.Equal(8L, Scalar(db, "SELECT count(*) FROM sqlite_schema WHERE type='index' AND sql IS NOT NULL"));
        // La FK compuesta de ProductSlots tiene dos columnas y una sola relación.
        Assert.Equal(12L, Scalar(db, """
            SELECT count(*) FROM sqlite_schema s JOIN pragma_foreign_key_list(s.name) f
            WHERE s.type='table' AND f.seq=0
            """));
        var state = db.Set<SiteState>().Single();
        Assert.Equal(1, state.Id);
        Assert.Null(state.PublishedRevisionId);
        Assert.Null(state.DraftRevisionId);
        Assert.Equal(0, state.Sequence);
        Assert.Equal(Enum.GetValues<TimeSlot>(), db.Set<Slot>().ToArray().Select(s => s.Code).Order());
        Assert.Empty(db.Set<Product>());
        Assert.Empty(db.Set<Revision>());
        Assert.Empty(db.Set<Photo>());
        Assert.Equal(0L, Scalar(db, "SELECT count(*) FROM Availabilities"));
        CheckIntegrity(db);
    }

    [Fact]
    public void LatestMigratedGuardsMatchTheModel()
    {
        using var db = new BakedWithLoveDbContext(options);
        db.Database.Migrate(Initial);
        db.Database.OpenConnection();
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT sql FROM sqlite_schema WHERE type='trigger'";
        using var reader = command.ExecuteReader();
        var actual = new List<string>();
        while (reader.Read()) actual.Add(reader.GetString(0).ReplaceLineEndings("\n"));
        var expected = SchemaGuards.Statements().Select(sql => sql.TrimEnd(';').ReplaceLineEndings("\n"));
        Assert.Equal(20, actual.Count);
        Assert.Equal(expected.Order(), actual.Order());
    }

    [Theory]
    [InlineData("DELETE FROM SiteState")]
    [InlineData("INSERT OR REPLACE INTO SiteState(Id, Sequence) VALUES (1, 5)")]
    [InlineData("INSERT INTO SiteState(Id, Sequence) VALUES (2, 0)")]
    public void MigratedStateRemainsUnique(string mutation)
    {
        using var db = OpenInitial();
        var error = Assert.Throws<SqliteException>(() => Scalar(db, mutation));
        Assert.Equal(1811, error.SqliteExtendedErrorCode);
        Assert.Equal(0, db.Set<SiteState>().Single().Sequence);
    }

    [Fact]
    public void PublishedContentRemainsProtectedAfterReopening()
    {
        using (var db = OpenInitial())
        {
            var row = db.AddDraft(new MenuDraft(), BusinessSchedule.Regular(), "test", DateTime.UtcNow);
            db.SaveChanges();
            row.PublishedAtUtc = row.CreatedAtUtc;
            db.SaveChanges();
        }
        using var reopened = OpenInitial();
        var error = Assert.Throws<SqliteException>(() => Scalar(reopened, "DELETE FROM WeeklyDays"));
        Assert.Equal(1811, error.SqliteExtendedErrorCode);
        Assert.Equal(7, reopened.Set<WeeklyDay>().Count());
        Assert.Throws<SqliteException>(() => Scalar(reopened, "UPDATE Revisions SET PublishedAtUtc=NULL"));
    }

    [Fact]
    public void ReapplyingPreservesARealDraftAcrossConnections()
    {
        var draft = new MenuDraft();
        var product = new ProductEntry(Guid.NewGuid(), "Test", "Test", ProductCategory.Drinks, null,
            [TimeSlot.Morning, TimeSlot.Afternoon]);
        draft.Save(new(product, Visibility.Included, StockStatus.SoldOut), 0, null);
        using (var db = OpenInitial())
        {
            db.Add(new Product(product.ProductId));
            db.AddDraft(draft, BusinessSchedule.Regular(), "test", DateTime.UtcNow);
            db.SaveChanges();
            db.Set<SiteState>().Single().DraftRevisionId = draft.Id;
            db.SaveChanges();
        }

        using var reopened = OpenInitial();
        reopened.Database.Migrate(Initial);
        Assert.Single(reopened.Database.GetAppliedMigrations());
        Assert.Equal(draft.Id, reopened.Set<SiteState>().Single().DraftRevisionId);
        var copy = reopened.ReadDraft(draft.Id);
        Assert.Equal(draft.DraftVersion, copy.DraftVersion);
        Assert.Equivalent(draft.Items.ToArray(), copy.Items.ToArray(), strict: true);
        Assert.Equal(3, reopened.Set<Slot>().Count());
        CheckIntegrity(reopened);
    }

    [Fact]
    public void DownAndUpRebuildTheInitialSchemaInADisposableFile()
    {
        using (var db = OpenInitial())
        {
            db.AddDraft(new MenuDraft(), BusinessSchedule.Regular(), "test", DateTime.UtcNow);
            db.SaveChanges();
            db.Database.Migrate(Migration.InitialDatabase);
            Assert.Empty(db.Database.GetAppliedMigrations());
            Assert.Equal(0L, Scalar(db, """
                SELECT count(*) FROM sqlite_schema WHERE type IN ('table','trigger')
                AND name NOT GLOB 'sqlite_*' AND name NOT GLOB '__EF*'
                """));
            CheckIntegrity(db);
        }

        using var rebuilt = OpenInitial();
        Assert.Single(rebuilt.Set<SiteState>());
        Assert.Equal(20L, Scalar(rebuilt, "SELECT count(*) FROM sqlite_schema WHERE type='trigger'"));
        Assert.Empty(rebuilt.Set<Revision>());
        CheckIntegrity(rebuilt);
    }

    [Fact]
    public void SnapshotMatchesCurrentModelAndEachMigrationHasOnlyExpectedChanges()
    {
        using var db = new BakedWithLoveDbContext(options);
        var current = db.GetService<IDesignTimeModel>().Model.GetRelationalModel();
        Assert.False(db.Database.HasPendingModelChanges());
        var differ = db.GetService<IMigrationsModelDiffer>();
        var identity = IdentityModel(db);
        var third = SessionsModel(db);
        var commercial = differ.GetDifferences(third, current);
        Assert.Equal(10, commercial.Count);
        Assert.Equal(new[] { "Operations", "StockBatches", "StockChanges" },
            commercial.OfType<CreateTableOperation>().Select(t => t.Name).Order());
        Assert.Equal(7, commercial.OfType<CreateIndexOperation>().Count());
        var fourth = new BakedWithLove.Api.Data.Migrations.AddCommercialOperations();
        var target = db.GetService<IModelRuntimeInitializer>().Initialize(fourth.TargetModel, designTime: true);
        Assert.Empty(differ.GetDifferences(target.GetRelationalModel(), current));
        Assert.Equal(new[] { "StockChanges", "StockBatches", "Operations" },
            fourth.DownOperations.Select(o => Assert.IsType<DropTableOperation>(o).Name));
        Assert.Equal(10, fourth.UpOperations.Count);
        Assert.All(fourth.UpOperations, o => Assert.True(o is CreateTableOperation or CreateIndexOperation));
        var sessions = differ.GetDifferences(identity, third);
        Assert.Equal(3, sessions.Count);
        Assert.Equal("AdministrativeSessions", Assert.Single(sessions.OfType<CreateTableOperation>()).Name);
        Assert.Equal(new[] { "IX_AdministrativeSessions_ExpiresAtUtc", "IX_AdministrativeSessions_UserId" },
            sessions.OfType<CreateIndexOperation>().Select(index => index.Name).Order());
        var changes = differ.GetDifferences(InitialModel(db), identity);
        Assert.Equal(10, changes.Count);
        Assert.Equal(new[] { "AspNetUserClaims", "AspNetUserLogins", "AspNetUserTokens", "AspNetUsers" }.Order(),
            changes.OfType<CreateTableOperation>().Select(t => t.Name).Order());
        Assert.Equal(new[] { "EmailIndex", "UserNameIndex", "IX_AspNetUserClaims_UserId",
            "IX_AspNetUserLogins_UserId", "IX_Revisions_AuthorId" }.Order(),
            changes.OfType<CreateIndexOperation>().Select(i => i.Name).Order());
        var author = Assert.Single(changes.OfType<AddForeignKeyOperation>());
        Assert.Equal("Revisions", author.Table);
        Assert.Equal("AuthorId", Assert.Single(author.Columns));
        Assert.Equal("AspNetUsers", author.PrincipalTable);
        Assert.Equal(ReferentialAction.NoAction, author.OnDelete);
    }

    public void Dispose() => directory.Delete(recursive: true);
}
