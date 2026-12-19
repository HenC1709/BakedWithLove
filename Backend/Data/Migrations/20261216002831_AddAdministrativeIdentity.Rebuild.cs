using Microsoft.EntityFrameworkCore.Migrations;

namespace BakedWithLove.Api.Data.Migrations;

public partial class AddAdministrativeIdentity
{
    private static void BeginCatalogChange(MigrationBuilder migration)
    {
        // El primer DDL sobre main reserva el escritor incluso si el script usa BEGIN diferido.
        migration.Sql("""
            CREATE TABLE main.bwl_IdentityGuard (
                foreign_keys_required INTEGER NOT NULL DEFAULT 1,
                invalid_references INTEGER NOT NULL DEFAULT 1,
                unknown_author INTEGER NOT NULL DEFAULT 1,
                unexpected_trigger INTEGER NOT NULL DEFAULT 1,
                catalog_changed INTEGER NOT NULL DEFAULT 1
            );
            """);
        CheckReferences(migration);
    }

    private static void CheckReferences(MigrationBuilder migration) =>
        migration.Sql("""
            INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (foreign_keys_required)
            SELECT NULL WHERE (SELECT foreign_keys FROM pragma_foreign_keys) IS NOT 1;
            INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (invalid_references)
            SELECT NULL WHERE EXISTS (SELECT 1 FROM pragma_foreign_key_check);
            """);

    private static void RebuildRevisions(MigrationBuilder migration, bool requireAuthor)
    {
        string[] dependents = ["ProductEntries", "ProductSlots", "WeeklyDays", "SpecialDays"];
        string[] snapshots = ["Revisions", "SiteState", .. dependents];

        foreach (var table in snapshots)
            migration.Sql($"CREATE TEMP TABLE bwl_{table} AS SELECT * FROM main.{table};");

        foreach (var guard in CatalogGuards())
            migration.Sql($"DROP TRIGGER main.{guard.Name};");

        migration.Sql("""
            INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (unexpected_trigger)
            SELECT NULL WHERE EXISTS (
                SELECT 1 FROM main.sqlite_schema WHERE type = 'trigger'
                AND tbl_name IN ('Revisions','SiteState','ProductEntries','ProductSlots','WeeklyDays','SpecialDays','Photos')
            );
            UPDATE main.SiteState SET PublishedRevisionId = NULL, DraftRevisionId = NULL;
            """);

        // Vaciar primero las hijas evita las cascadas implícitas de DROP TABLE con las FK activas.
        foreach (var table in dependents.Reverse())
            migration.Sql($"DELETE FROM main.{table};");

        migration.Sql("""
            DELETE FROM main.Revisions;
            DROP TABLE main.Revisions;
            """);
        CreateRevisions(migration, requireAuthor);

        foreach (var table in dependents)
            migration.Sql($"INSERT INTO main.{table} SELECT * FROM temp.bwl_{table};");

        migration.Sql("""
            UPDATE main.SiteState
            SET (PublishedRevisionId, DraftRevisionId) =
                (SELECT PublishedRevisionId, DraftRevisionId FROM temp.bwl_SiteState WHERE Id = 1);
            """);

        foreach (var table in snapshots)
        {
            migration.Sql($"""
                INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (catalog_changed)
                SELECT NULL WHERE EXISTS (SELECT * FROM temp.bwl_{table} EXCEPT SELECT * FROM main.{table})
                               OR EXISTS (SELECT * FROM main.{table} EXCEPT SELECT * FROM temp.bwl_{table});
                DROP TABLE temp.bwl_{table};
                """);
        }

        foreach (var guard in CatalogGuards())
            migration.Sql(guard.Sql);
    }

    private static void CreateRevisions(MigrationBuilder migration, bool requireAuthor)
    {
        var author = requireAuthor
            ? "CONSTRAINT FK_Revisions_AspNetUsers_AuthorId FOREIGN KEY (AuthorId) REFERENCES AspNetUsers (Id) ON DELETE NO ACTION,"
            : "";

        migration.Sql($"""
            CREATE TABLE main.Revisions (
                Id TEXT NOT NULL CONSTRAINT PK_Revisions PRIMARY KEY,
                BaseRevisionId TEXT NULL,
                RestoredFromId TEXT NULL,
                AuthorId TEXT NOT NULL,
                CreatedAtUtc TEXT NOT NULL,
                PublishedAtUtc TEXT NULL,
                DraftVersion INTEGER NOT NULL,
                MiddayStarts INTEGER NOT NULL,
                AfternoonStarts INTEGER NOT NULL,
                DraftKey AS (CASE WHEN PublishedAtUtc IS NULL THEN 1 END),
                CONSTRAINT CK_Revision_Author CHECK (length(trim(AuthorId)) > 0),
                CONSTRAINT CK_Revision_Cuts CHECK (typeof(MiddayStarts) = 'integer' AND typeof(AfternoonStarts) = 'integer'
                    AND MiddayStarts >= 0 AND MiddayStarts < AfternoonStarts AND AfternoonStarts < 1440),
                CONSTRAINT CK_Revision_Date CHECK (PublishedAtUtc >= CreatedAtUtc),
                CONSTRAINT CK_Revision_Source CHECK (Id <> BaseRevisionId AND Id <> RestoredFromId),
                CONSTRAINT CK_Revision_Version CHECK (typeof(DraftVersion) = 'integer' AND DraftVersion >= 0),
                {author}
                CONSTRAINT FK_Revisions_Revisions_BaseRevisionId FOREIGN KEY (BaseRevisionId) REFERENCES Revisions (Id),
                CONSTRAINT FK_Revisions_Revisions_RestoredFromId FOREIGN KEY (RestoredFromId) REFERENCES Revisions (Id)
            );
            INSERT INTO main.Revisions
                (Id, BaseRevisionId, RestoredFromId, AuthorId, CreatedAtUtc, PublishedAtUtc, DraftVersion, MiddayStarts, AfternoonStarts)
            SELECT Id, BaseRevisionId, RestoredFromId, AuthorId, CreatedAtUtc, PublishedAtUtc, DraftVersion, MiddayStarts, AfternoonStarts
            FROM temp.bwl_Revisions;

            CREATE INDEX IX_Revisions_BaseRevisionId ON Revisions (BaseRevisionId);
            CREATE UNIQUE INDEX IX_Revisions_DraftKey ON Revisions (DraftKey) WHERE DraftKey IS NOT NULL;
            CREATE INDEX IX_Revisions_PublishedAtUtc ON Revisions (PublishedAtUtc) WHERE PublishedAtUtc IS NOT NULL;
            CREATE INDEX IX_Revisions_RestoredFromId ON Revisions (RestoredFromId);
            """);

        if (requireAuthor)
            migration.Sql("CREATE INDEX IX_Revisions_AuthorId ON Revisions (AuthorId);");
    }

    private static void FinishCatalogChange(MigrationBuilder migration)
    {
        CheckReferences(migration);
        migration.Sql("DROP TABLE main.bwl_IdentityGuard;");
    }
}
