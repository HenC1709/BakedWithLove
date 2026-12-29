using BakedWithLove.Api.Data;
using BakedWithLove.Api.Data.Entities;
using BakedWithLove.Api.Features.Availability;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Data;

public sealed partial class IdentityMigrationTests
{
    private static readonly string[] CommercialTables = ["Operations", "StockBatches", "StockChanges"];
    private const string Key = "ABCDEF01-0000-0000-0000-000000000001";
    private const string Batch = "ABCDEF02-0000-0000-0000-000000000002";
    private const string ProductKey = "00000000-0000-0000-0000-000000000005";

    private void PrepareThird()
    {
        Prepare(script: false, up: false);
        db.Database.Migrate(CatalogSchema.Sessions);
        Run($"INSERT INTO AdministrativeSessions(Id,UserId,CreatedAtUtc,ExpiresAtUtc) VALUES ('{new string('a', 64)}','test-1',100,200)");
        Verify(true, sessions: true);
        Assert.False(ProvisioningDatabase.Preflight(db, Connection.DataSource, initial: false));
    }

    private void SeedCommercialHistory()
    {
        var operation = new Operation
        {
            AuthorId = "test-1",
            OperationId = Guid.Parse(Key),
            Kind = "batch",
            NormalizationVersion = 1,
            Fingerprint = new byte[32],
            StatusCode = 201,
            ResultJson = "{}",
            ConfirmedAtUtc = 100,
            ExpiresAtUtc = 604900
        };
        var batch = new StockBatch(Guid.Parse(Batch), operation.AuthorId, operation.OperationId,
            Guid.Parse(Published), 42, 100, null);
        var change = new StockChange(batch.Id, Guid.Parse(ProductKey), StockStatus.Available, StockStatus.SoldOut, 9);
        db.AddRange(operation, batch, change);
        db.SaveChanges();
        Reopen();
        Assert.Equal(batch, db.Set<StockBatch>().Single());
        Assert.Equal(change, db.Set<StockChange>().Single());
        Assert.Equal(operation.OperationId, db.Set<Operation>().Single().OperationId);
    }

    private string[] PreviousRows() => [.. Contents(Catalog), .. Contents(Accounts), .. Contents("AdministrativeSessions")];

    [Fact]
    public void CommercialUpgradeDownAndReapplyPreserveThirdSchemaAndData()
    {
        PrepareThird();
        var original = PreviousRows();
        var schema = Rows("SELECT type,name,rootpage,sql FROM sqlite_schema WHERE name NOT GLOB 'sqlite_*'");
        foreach (var target in new[] { CatalogSchema.Commercial, CatalogSchema.Sessions, CatalogSchema.Commercial })
        {
            db.Database.Migrate(target);
            Reopen();
            var fourth = target == CatalogSchema.Commercial;
            Verify(true, sessions: true, commercial: fourth);
            Assert.Equal(original, PreviousRows());
            var current = Rows("SELECT type,name,rootpage,sql FROM sqlite_schema WHERE name NOT GLOB 'sqlite_*'");
            Assert.Empty(schema.Except(current));
            CheckGuards();
            Assert.Equal(fourth, ProvisioningDatabase.Preflight(db, Connection.DataSource, initial: false));
            if (fourth)
            {
                Assert.Empty(Contents(CommercialTables));
                SeedCommercialHistory();
                Assert.True(ProvisioningDatabase.Preflight(db, Connection.DataSource, initial: false));
            }
            else
                Assert.Equal(schema, current);
        }
    }

    [Theory]
    [InlineData(true, "CREATE TABLE \"StockChanges\"")]
    [InlineData(true, "INSERT INTO \"__EFMigrationsHistory\"")]
    [InlineData(false, "DROP TABLE \"Operations\"")]
    [InlineData(false, "DELETE FROM \"__EFMigrationsHistory\"")]
    public void CommercialFailureRestoresRowsSchemaAndHistory(bool up, string boundary)
    {
        PrepareThird();
        if (!up)
        {
            db.Database.Migrate();
            SeedCommercialHistory();
        }
        string[] Snapshot() => [.. OriginalState(false), .. Contents("AdministrativeSessions"),
            .. up ? Array.Empty<string>() : Contents(CommercialTables)];
        var before = Snapshot();
        hook.Before = sql =>
        {
            if (sql.TrimStart().StartsWith(boundary, StringComparison.Ordinal))
                throw new InjectedFailure(boundary);
        };
        try
        {
            Assert.Throws<InjectedFailure>(() => db.Database.Migrate(up ? CatalogSchema.Commercial : CatalogSchema.Sessions));
        }
        finally
        {
            hook.Before = null;
        }
        Reopen();
        Verify(true, sessions: true, commercial: !up);
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void CommercialPreflightRejectsMissingUniqueIndex()
    {
        db.Database.Migrate();
        Assert.True(ProvisioningDatabase.Preflight(db, Connection.DataSource));
        Run("DROP INDEX IX_StockBatches_ReversesBatchId");
        Assert.False(ProvisioningDatabase.Preflight(db, Connection.DataSource));
    }
}
