using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Data;

public sealed partial class IdentityMigrationTests
{
    private const string CopiesReady = "DROP TRIGGER main.guard_SiteState_DELETE";
    private const string TableDropped = "CREATE TABLE main.Revisions";
    private const string RowsRestoring = "INSERT INTO main.ProductEntries SELECT";
    private const string GuardsRestoring = "CREATE TRIGGER guard_Revisions_UPDATE";
    private static readonly string[] Accounts = ["AspNetUsers", "AspNetUserClaims", "AspNetUserTokens", "AspNetUserLogins"];

    public static IEnumerable<object[]> Interruptions()
    {
        foreach (var script in new[] { false, true })
            foreach (var up in new[] { false, true })
                foreach (var stage in new[] { CopiesReady, TableDropped, RowsRestoring, GuardsRestoring })
                    yield return [script, up, stage];
    }

    private void Prepare(bool script, bool up)
    {
        SeedHistory();
        if (up) return;
        Apply(script, true, reconcile: true);
        Run("""
            INSERT INTO AspNetUserClaims(UserId,ClaimType,ClaimValue) VALUES('test-1','bwl:permission','edit');
            INSERT INTO AspNetUserTokens VALUES('test-1','sample','sample',NULL);
            INSERT INTO AspNetUserLogins VALUES('sample','sample',NULL,'test-1');
            """);
    }

    private string[] OriginalState(bool up) =>
        [.. Contents(Catalog), .. Contents(up ? [] : Accounts),
         .. Rows("SELECT name,sql FROM sqlite_schema WHERE name NOT GLOB 'sqlite_*'"),
         .. Rows("SELECT * FROM __EFMigrationsHistory")];

    private void VerifyRecovery(bool up, string[] expected)
    {
        Verify(!up);
        Assert.Equal(expected, OriginalState(up));
        Reopen();
        Verify(!up);
        Assert.Equal(expected, OriginalState(up));
    }

    [Theory]
    [MemberData(nameof(Interruptions))]
    public void InterruptedReconstructionKeepsOriginalState(bool script, bool up, string stage)
    {
        Prepare(script, up);
        var before = OriginalState(up);
        var error = Assert.Throws<InjectedFailure>(() => Apply(script, up, up, stage, () =>
        {
            if (stage == CopiesReady)
                Assert.Equal(6L, Scalar("SELECT count(*) FROM sqlite_temp_schema WHERE name GLOB 'bwl_*'"));
            if (stage == TableDropped)
                Assert.Null(Scalar("SELECT name FROM sqlite_schema WHERE name='Revisions'"));
            if (stage == RowsRestoring)
                Assert.Equal(3L, Scalar("SELECT count(*) FROM Revisions"));
            if (stage == GuardsRestoring)
                Assert.Equal(3L, Scalar("SELECT count(*) FROM sqlite_schema WHERE type='trigger'"));
            throw new InjectedFailure(stage);
        }));
        Assert.Equal(stage, error.Message);
        VerifyRecovery(up, before);
        Apply(script, up, reconcile: up);
        Verify(up);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FailedHistoryWriteRevertsSchemaAndRows(bool script, bool up)
    {
        Prepare(script, up);
        var before = OriginalState(up);
        Run($"""
            CREATE TEMP TRIGGER reject_history AFTER {(up ? "INSERT" : "DELETE")} ON main.__EFMigrationsHistory
            BEGIN
                SELECT RAISE(ROLLBACK, 'history-failure');
            END;
            """);
        var error = Assert.Throws<SqliteException>(() => Apply(script, up, reconcile: up));
        Assert.Contains("history-failure", error.Message);
        VerifyRecovery(up, before);
        Apply(script, up, reconcile: up);
        Verify(up);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FinalForeignKeyCheckAbortsBeforeHistory(bool script)
    {
        SeedHistory();
        var before = OriginalState(true);
        var error = Assert.Throws<SqliteException>(() => Apply(script, true, true, GuardsRestoring, () =>
        {
            Run("""
                PRAGMA defer_foreign_keys=ON;
                INSERT INTO Availabilities VALUES('missing','Available',0);
                """);
            Assert.Equal("Availabilities", Scalar("PRAGMA foreign_key_check"));
        }));
        Assert.Contains("invalid_references", error.Message);
        VerifyRecovery(true, before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CorruptedTemporaryCopyCannotReplaceOriginal(bool script)
    {
        SeedHistory();
        var before = OriginalState(true);
        var error = Assert.Throws<SqliteException>(() => Apply(script, true, true, CopiesReady, () =>
            Run("UPDATE temp.bwl_SiteState SET Sequence=777")));
        Assert.Contains("catalog_changed", error.Message);
        VerifyRecovery(true, before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthorValidationHoldsWriterLock(bool script)
    {
        SeedHistory();
        var before = Contents(Catalog);
        Apply(script, true, marker: AuthorGate, inject: () =>
        {
            using var writer = new SqliteConnection(Connection.ConnectionString);
            writer.Open();
            using var command = writer.CreateCommand();
            command.CommandTimeout = 1;
            command.CommandText = "UPDATE SiteState SET Sequence=100";
            var busy = Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
            Assert.Equal(5, busy.SqliteErrorCode);
            ImportVerifiedAuthors();
        });
        Verify(true);
        CheckCatalog(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConnectionWithoutEnforcementIsRejectedAndDiscarded(bool script)
    {
        db.Database.Migrate(CatalogSchema.Initial);
        var before = OriginalState(true);
        Run("PRAGMA foreign_keys=OFF");
        Assert.Equal(0L, Scalar("PRAGMA foreign_keys"));
        var error = Assert.Throws<SqliteException>(() => Apply(script, true));
        Assert.Contains("foreign_keys_required", error.Message);
        Assert.Equal(0L, Scalar("SELECT count(*) FROM sqlite_temp_schema WHERE name GLOB 'bwl_*'"));
        Reopen();
        Verify(false);
        Assert.Equal(before, OriginalState(true));
    }
}
