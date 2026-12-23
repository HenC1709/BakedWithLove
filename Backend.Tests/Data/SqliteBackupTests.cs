using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using BakedWithLove.Api.Features.Catalog;
using BakedWithLove.Api.Features.Publishing;
using BakedWithLove.Api.Features.Scheduling;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Stock = BakedWithLove.Api.Features.Availability.Availability;

namespace BakedWithLove.Api.Tests.Data;

public sealed class SqliteBackupTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bwl-backup-");

    private static BakedWithLoveDbContext Open(string path)
    {
        var builder = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(builder, path);
        return new BakedWithLoveDbContext(builder.Options);
    }

    [Fact]
    public void BackupRecoversCommittedWalDataWithoutSourceSidecars()
    {
        var path = Path.Combine(directory.FullName, "source.db");
        var backup = Path.Combine(directory.FullName, "backup.db");
        var restore = directory.CreateSubdirectory("restore");
        var photo = new Photo(Guid.NewGuid(), "test-key", "webp", 1, 1, 100, true);
        var stock = new Stock(Guid.NewGuid(), StockStatus.Available);
        stock.Change(StockStatus.SoldOut, 0);
        var entry = new ProductEntry(stock.ProductId, "Test", "Test", ProductCategory.Drinks, 1, [TimeSlot.Morning])
        {
            PhotoId = photo.Id,
            Alt = "Test"
        };
        var draft = new MenuDraft();
        draft.Save(new(entry, Visibility.Included, null), 0, stock);

        using (var source = Open(path))
        {
            source.Database.Migrate(CatalogSchema.Initial);
            source.Database.OpenConnection();
            var connection = (SqliteConnection)source.Database.GetDbConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA journal_mode";
            Assert.Equal("wal", command.ExecuteScalar());
            command.CommandText = "PRAGMA wal_autocheckpoint=0";
            command.ExecuteNonQuery();
            command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE)";
            Assert.Equal(0L, command.ExecuteScalar());

            using (var transaction = source.Database.BeginTransaction())
            {
                source.AddRange(new Product(stock.ProductId), stock, photo);
                var row = source.AddDraft(draft, BusinessSchedule.Regular(), "test", DateTime.UtcNow);
                source.SaveChanges();
                row.PublishedAtUtc = row.CreatedAtUtc;
                source.SaveChanges();
                source.Set<SiteState>().Single().PublishedRevisionId = draft.Id;
                source.SaveChanges();
                Assert.Equal(1, source.IncrementPublicSequence());
                transaction.Commit();
            }

            Assert.True(new FileInfo(path + "-wal").Length > 32);
            using var destination = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = backup,
                Pooling = false
            }.ToString());
            destination.Open();
            connection.BackupDatabase(destination);
        }

        var restoredPath = Path.Combine(restore.FullName, "restored.db");
        File.Copy(backup, restoredPath);
        using var db = Open(restoredPath);
        db.Database.OpenConnection();
        using var check = db.Database.GetDbConnection().CreateCommand();
        check.CommandText = "PRAGMA integrity_check";
        Assert.Equal("ok", check.ExecuteScalar());
        check.CommandText = "PRAGMA foreign_key_check";
        Assert.Null(check.ExecuteScalar());
        Assert.Equal(CatalogSchema.Initial, Assert.Single(db.Database.GetAppliedMigrations()));
        Assert.Equal(new[] { CatalogSchema.Identity, CatalogSchema.Sessions, CatalogSchema.Commercial }, db.Database.GetPendingMigrations());
        var state = db.Set<SiteState>().Single();
        Assert.Equal(1, state.Sequence);
        Assert.Equal(draft.Id, state.PublishedRevisionId);
        var revision = db.ReadPublished(draft.Id);
        Assert.Equal(draft.DraftVersion, revision.DraftVersion);
        Assert.Equal(photo.Id, Assert.Single(db.Set<ProductEntryRow>()).PhotoId);
        Assert.Equal(photo, Assert.Single(db.Set<Photo>()));
        var recovered = Assert.Single(db.Set<Stock>());
        Assert.Equal(stock.ProductId, recovered.ProductId);
        Assert.Equal(1, recovered.StockVersion);
        Assert.Equal(StockStatus.SoldOut, recovered.Status);
        var error = Assert.Throws<SqliteException>(() => db.Database.ExecuteSqlRaw("DELETE FROM Revisions"));
        Assert.Equal(1811, error.SqliteExtendedErrorCode);
    }

    public void Dispose() => directory.Delete(recursive: true);
}
