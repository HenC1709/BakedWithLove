BEGIN TRANSACTION;
DROP TABLE "AspNetUserClaims";

DROP TABLE "AspNetUserLogins";

DROP TABLE "AspNetUserTokens";

DROP TABLE "AspNetUsers";

DROP INDEX "IX_Revisions_AuthorId";

CREATE TABLE "ef_temp_Revisions" (
    "Id" TEXT NOT NULL CONSTRAINT "PK_Revisions" PRIMARY KEY,
    "AfternoonStarts" INTEGER NOT NULL,
    "AuthorId" TEXT NOT NULL,
    "BaseRevisionId" TEXT NULL,
    "CreatedAtUtc" TEXT NOT NULL,
    "DraftKey" AS (CASE WHEN PublishedAtUtc IS NULL THEN 1 END),
    "DraftVersion" INTEGER NOT NULL,
    "MiddayStarts" INTEGER NOT NULL,
    "PublishedAtUtc" TEXT NULL,
    "RestoredFromId" TEXT NULL,
    CONSTRAINT "CK_Revision_Author" CHECK (length(trim(AuthorId)) > 0),
    CONSTRAINT "CK_Revision_Cuts" CHECK (typeof(MiddayStarts) = 'integer' AND typeof(AfternoonStarts) = 'integer' AND MiddayStarts >= 0 AND MiddayStarts < AfternoonStarts AND AfternoonStarts < 1440),
    CONSTRAINT "CK_Revision_Date" CHECK (PublishedAtUtc >= CreatedAtUtc),
    CONSTRAINT "CK_Revision_Source" CHECK (Id <> BaseRevisionId AND Id <> RestoredFromId),
    CONSTRAINT "CK_Revision_Version" CHECK (typeof(DraftVersion) = 'integer' AND DraftVersion >= 0),
    CONSTRAINT "FK_Revisions_Revisions_BaseRevisionId" FOREIGN KEY ("BaseRevisionId") REFERENCES "Revisions" ("Id"),
    CONSTRAINT "FK_Revisions_Revisions_RestoredFromId" FOREIGN KEY ("RestoredFromId") REFERENCES "Revisions" ("Id")
);

INSERT INTO "ef_temp_Revisions" ("Id", "AfternoonStarts", "AuthorId", "BaseRevisionId", "CreatedAtUtc", "DraftVersion", "MiddayStarts", "PublishedAtUtc", "RestoredFromId")
SELECT "Id", "AfternoonStarts", "AuthorId", "BaseRevisionId", "CreatedAtUtc", "DraftVersion", "MiddayStarts", "PublishedAtUtc", "RestoredFromId"
FROM "Revisions";

COMMIT;

PRAGMA foreign_keys = 0;

BEGIN TRANSACTION;
DROP TABLE "Revisions";

ALTER TABLE "ef_temp_Revisions" RENAME TO "Revisions";

COMMIT;

PRAGMA foreign_keys = 1;

BEGIN TRANSACTION;
CREATE INDEX "IX_Revisions_BaseRevisionId" ON "Revisions" ("BaseRevisionId");

CREATE UNIQUE INDEX "IX_Revisions_DraftKey" ON "Revisions" ("DraftKey") WHERE DraftKey IS NOT NULL;

CREATE INDEX "IX_Revisions_PublishedAtUtc" ON "Revisions" ("PublishedAtUtc") WHERE PublishedAtUtc IS NOT NULL;

CREATE INDEX "IX_Revisions_RestoredFromId" ON "Revisions" ("RestoredFromId");

COMMIT;

DELETE FROM "__EFMigrationsHistory"
WHERE "MigrationId" = '20261216002831_AddAdministrativeIdentity';

