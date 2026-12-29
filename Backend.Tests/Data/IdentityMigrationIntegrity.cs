using BakedWithLove.Api.Data.Configurations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BakedWithLove.Api.Tests.Data;

public sealed partial class IdentityMigrationTests
{
    private void Verify(bool identity, bool sessions = false, bool commercial = false)
    {
        Assert.Equal(1L, Scalar("PRAGMA foreign_keys"));
        Assert.Equal("wal", Scalar("PRAGMA journal_mode"));
        Assert.Equal(2L, Scalar("PRAGMA synchronous"));
        Assert.Equal(5, Connection.DefaultTimeout);
        Assert.Equal(5, db.Database.GetCommandTimeout());
        using var probe = Connection.CreateCommand();
        Assert.Equal(5, probe.CommandTimeout);
        var settings = new SqliteConnectionStringBuilder(Connection.ConnectionString);
        Assert.False(settings.Pooling);
        Assert.Equal(SqliteCacheMode.Private, settings.Cache);
        Assert.Equal("ok", Scalar("PRAGMA integrity_check"));
        Assert.Null(Scalar("PRAGMA foreign_key_check"));
        Assert.Equal(0L, Scalar("SELECT count(*) FROM sqlite_temp_schema WHERE name GLOB 'bwl_*'"));
        Assert.Equal(0L, Scalar("SELECT count(*) FROM sqlite_schema WHERE name GLOB 'bwl_*'"));
        Assert.Equal(0L, Scalar("SELECT count(*) FROM __EFMigrationsLock"));
        string[] expected = commercial ? [CatalogSchema.Initial, CatalogSchema.Identity, CatalogSchema.Sessions, CatalogSchema.Commercial]
            : sessions ? [CatalogSchema.Initial, CatalogSchema.Identity, CatalogSchema.Sessions]
            : identity ? [CatalogSchema.Initial, CatalogSchema.Identity] : [CatalogSchema.Initial];
        Assert.Equal(expected, db.Database.GetAppliedMigrations().ToArray());

        var model = commercial ? db.Model.GetRelationalModel() : sessions ? CatalogSchema.SessionsModel(db)
            : identity ? CatalogSchema.IdentityModel(db) : CatalogSchema.InitialModel(db);
        Assert.Equal(commercial ? 18L : sessions ? 15L : identity ? 14L : 10L, Scalar("""
            SELECT count(*) FROM sqlite_schema WHERE type='table'
            AND name NOT GLOB 'sqlite_*' AND name NOT GLOB '__EF*'
            """));
        Assert.Equal(commercial ? 23L : sessions ? 17L : identity ? 16L : 12L, Scalar("""
            SELECT count(*) FROM sqlite_schema s JOIN pragma_foreign_key_list(s.name) f
            WHERE s.type='table' AND f.seq=0
            """));
        foreach (var table in model.Tables)
        {
            foreach (var fk in table.ForeignKeyConstraints)
            {
                for (var i = 0; i < fk.Columns.Count; i++)
                    Assert.Equal(1L, Scalar($"""
                        SELECT count(*) FROM pragma_foreign_key_list('{table.Name}')
                        WHERE "from"='{fk.Columns[i].Name}' AND "table"='{fk.PrincipalTable.Name}'
                        AND "to"='{fk.PrincipalColumns[i].Name}' AND seq={i}
                        AND replace(on_delete,' ','')=upper('{fk.OnDeleteAction}')
                        """));
            }
            foreach (var index in table.Indexes)
            {
                Assert.Equal(1L, Scalar($"""
                    SELECT count(*) FROM pragma_index_list('{table.Name}')
                    WHERE name='{index.Name}' AND "unique"={(index.IsUnique ? 1 : 0)}
                    AND partial={(index.Filter == null ? 0 : 1)}
                    """));
                Assert.Equal(string.Join(",", index.Columns.Select(c => c.Name)),
                    Scalar($"SELECT group_concat(name, ',') FROM (SELECT name FROM pragma_index_info('{index.Name}') ORDER BY seqno)"));
            }
        }

        Assert.Equal(commercial ? 22L : sessions ? 15L : identity ? 13L : 8L, Scalar("SELECT count(*) FROM sqlite_schema WHERE type='index' AND sql IS NOT NULL"));
        Assert.Equal(20L, Scalar("SELECT count(*) FROM sqlite_schema WHERE type='trigger'"));
        foreach (var definition in SchemaGuards.Statements())
        {
            var name = definition.Split(' ')[2];
            var actual = Assert.IsType<string>(Scalar($"SELECT sql FROM sqlite_schema WHERE type='trigger' AND name='{name}'"));
            Assert.Equal(definition.TrimEnd(';').ReplaceLineEndings(), actual.ReplaceLineEndings());
        }
    }

    private void Reject(string sql, int code = 1811)
    {
        var error = Assert.Throws<SqliteException>(() => Run(sql));
        Assert.Equal(code, error.SqliteExtendedErrorCode);
    }

    private void CheckIdentityPlans()
    {
        var queries = new Dictionary<string, string>
        {
            ["UserNameIndex"] = "SELECT Id FROM AspNetUsers WHERE NormalizedUserName='TEST'",
            ["EmailIndex"] = "SELECT Id FROM AspNetUsers WHERE NormalizedEmail='TEST'",
            ["IX_AspNetUserClaims_UserId"] = "SELECT ClaimValue FROM AspNetUserClaims WHERE UserId='test-1'",
            ["IX_AspNetUserLogins_UserId"] = "SELECT ProviderKey FROM AspNetUserLogins WHERE UserId='test-1'",
            ["IX_Revisions_AuthorId"] = "SELECT Id FROM Revisions WHERE AuthorId='test-1'"
        };
        foreach (var (index, query) in queries)
        {
            using var command = Connection.CreateCommand();
            command.CommandText = "EXPLAIN QUERY PLAN " + query;
            using var reader = command.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Contains(index, reader.GetString(3));
        }
    }

    private void CheckGuards()
    {
        Reject("DELETE FROM SiteState");
        Reject("INSERT OR REPLACE INTO SiteState SELECT * FROM SiteState");
        Reject("UPDATE SiteState SET Sequence=0");
        Reject($"UPDATE Revisions SET DraftVersion=1 WHERE Id='{Published}'");
        Reject($"DELETE FROM Revisions WHERE Id='{Published}'");
        Reject($"INSERT OR REPLACE INTO Revisions(Id,AuthorId,CreatedAtUtc,DraftVersion,MiddayStarts,AfternoonStarts) VALUES ('{Published}','test-1','2026-01-01',1,690,900)");
        Reject("UPDATE Photos SET StorageKey='new'");
        Reject("INSERT OR REPLACE INTO Photos SELECT * FROM Photos");
        foreach (var table in new[] { "ProductEntries", "ProductSlots", "WeeklyDays", "SpecialDays" })
        {
            Reject($"INSERT INTO {table} SELECT * FROM {table} WHERE RevisionId='{Published}'");
            Reject($"UPDATE {table} SET RevisionId='{Draft}' WHERE RevisionId='{Published}'");
            Reject($"DELETE FROM {table} WHERE RevisionId='{Published}'");
        }

        Reject("INSERT INTO Revisions(Id,AuthorId,CreatedAtUtc,DraftVersion,MiddayStarts,AfternoonStarts) VALUES ('other','test-1','2026-01-01',0,690,900)", 2067);
        foreach (var invalid in new[] { "AuthorId=' '", "MiddayStarts=900", "DraftVersion=-1", "BaseRevisionId=Id" })
            Reject($"UPDATE Revisions SET {invalid} WHERE Id='{Draft}'", 275);
        Reject("INSERT INTO Revisions(Id,AuthorId,CreatedAtUtc,PublishedAtUtc,DraftVersion,MiddayStarts,AfternoonStarts) VALUES ('bad','test-1','2026-02-01','2026-01-01',0,690,900)", 275);
    }
}
