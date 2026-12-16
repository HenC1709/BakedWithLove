using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Data;

public sealed class PublicSequenceTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("bwl-sequence-");
    private readonly DbContextOptions<BakedWithLoveDbContext> options;

    public PublicSequenceTests()
    {
        var builder = new DbContextOptionsBuilder<BakedWithLoveDbContext>();
        SqliteStorage.Configure(builder, Path.Combine(directory.FullName, "catalog.db"));
        options = builder.Options;
        using var db = new BakedWithLoveDbContext(options);
        db.Database.Migrate(CatalogSchema.Initial);
    }

    [Fact]
    public async Task ConcurrentWritersCommitDistinctConsecutiveValues()
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<long> Write()
        {
            using var db = new BakedWithLoveDbContext(options);
            db.Database.OpenConnection();
            await start.Task.ConfigureAwait(false);
            using var transaction = db.Database.BeginTransaction();
            db.Add(new Product(Guid.NewGuid()));
            db.SaveChanges();
            var value = db.IncrementPublicSequence();
            transaction.Commit();
            return value;
        }

        var writers = Enumerable.Range(0, 4).Select(_ => Write()).ToArray();
        start.SetResult();
        var results = await Task.WhenAll(writers);
        Assert.Equal(new long[] { 1, 2, 3, 4 }, results.Order());
        using var verify = new BakedWithLoveDbContext(options);
        Assert.Equal(4, verify.Set<Product>().Count());
        Assert.Equal(4, verify.Set<SiteState>().Single().Sequence);
    }

    [Fact]
    public void FailedWriteRollsBackBothDataAndSequence()
    {
        using (var db = new BakedWithLoveDbContext(options))
        {
            using var transaction = db.Database.BeginTransaction();
            db.Add(new Product(Guid.NewGuid()));
            db.SaveChanges();
            Assert.Equal(1, db.IncrementPublicSequence());
            var error = Assert.Throws<SqliteException>(() =>
                db.Database.ExecuteSqlRaw("DELETE FROM SiteState"));
            Assert.Equal(19, error.SqliteErrorCode);
            transaction.Rollback();
        }

        using var verify = new BakedWithLoveDbContext(options);
        Assert.Empty(verify.Set<Product>());
        Assert.Equal(0, verify.Set<SiteState>().Single().Sequence);
    }

    [Fact]
    public void RequiresTransactionAndRefreshesTrackedTokenWithoutDiscardingEdits()
    {
        using var db = new BakedWithLoveDbContext(options);
        Assert.Throws<InvalidOperationException>(() => db.IncrementPublicSequence());
        using var transaction = db.Database.BeginTransaction();
        var state = db.Set<SiteState>().Single();
        state.DraftRevisionId = Guid.NewGuid();
        Assert.Throws<InvalidOperationException>(() => db.IncrementPublicSequence());
        Assert.NotNull(state.DraftRevisionId);
        db.Entry(state).Reload();
        Assert.Equal(1, db.IncrementPublicSequence());
        Assert.Equal(1, state.Sequence);
        Assert.Equal(1, db.Entry(state).Property(s => s.Sequence).OriginalValue);
        transaction.Commit();
    }

    [Fact]
    public void ExhaustedSequenceCannotWrapOrBecomeFloatingPoint()
    {
        using var db = new BakedWithLoveDbContext(options);
        db.Set<SiteState>().Single().Sequence = long.MaxValue;
        db.SaveChanges();
        using var transaction = db.Database.BeginTransaction();
        Assert.Throws<InvalidOperationException>(() => db.IncrementPublicSequence());
        Assert.Equal(long.MaxValue, db.Set<SiteState>().Select(s => s.Sequence).Single());
        transaction.Rollback();
    }

    [Fact]
    public void DeferredReaderKeepsOneSnapshotAcrossWriterCommit()
    {
        using var reader = new BakedWithLoveDbContext(options);
        reader.Database.OpenConnection();
        var connection = (SqliteConnection)reader.Database.GetDbConnection();
        using var snapshot = connection.BeginTransaction(deferred: true);
        using var enlisted = reader.Database.UseTransaction(snapshot);
        long Sequence() => reader.Set<SiteState>().Select(s => s.Sequence).Single();
        Assert.Equal(0, Sequence());

        using (var writer = new BakedWithLoveDbContext(options))
        {
            using var transaction = writer.Database.BeginTransaction();
            writer.Add(new Product(Guid.NewGuid()));
            writer.SaveChanges();
            writer.IncrementPublicSequence();
            transaction.Commit();
        }

        Assert.Empty(reader.Set<Product>());
        Assert.Equal(0, Sequence());
        enlisted!.Commit();
        Assert.Equal(1, Sequence());
        Assert.Single(reader.Set<Product>());
    }

    public void Dispose() => directory.Delete(recursive: true);
}
