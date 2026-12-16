BEGIN TRANSACTION;
CREATE TABLE "AspNetUsers" (
    "Id" TEXT NOT NULL CONSTRAINT "PK_AspNetUsers" PRIMARY KEY,
    "IsActive" INTEGER NOT NULL,
    "CreatedAtUtc" TEXT NOT NULL,
    "UserName" TEXT NULL,
    "NormalizedUserName" TEXT NULL,
    "Email" TEXT NULL,
    "NormalizedEmail" TEXT NULL,
    "EmailConfirmed" INTEGER NOT NULL,
    "PasswordHash" TEXT NULL,
    "SecurityStamp" TEXT NULL,
    "ConcurrencyStamp" TEXT NULL,
    "PhoneNumber" TEXT NULL,
    "PhoneNumberConfirmed" INTEGER NOT NULL,
    "TwoFactorEnabled" INTEGER NOT NULL,
    "LockoutEnd" TEXT NULL,
    "LockoutEnabled" INTEGER NOT NULL,
    "AccessFailedCount" INTEGER NOT NULL
);

CREATE TABLE "AspNetUserClaims" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_AspNetUserClaims" PRIMARY KEY AUTOINCREMENT,
    "UserId" TEXT NOT NULL,
    "ClaimType" TEXT NULL,
    "ClaimValue" TEXT NULL,
    CONSTRAINT "FK_AspNetUserClaims_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);

CREATE TABLE "AspNetUserLogins" (
    "LoginProvider" TEXT NOT NULL,
    "ProviderKey" TEXT NOT NULL,
    "ProviderDisplayName" TEXT NULL,
    "UserId" TEXT NOT NULL,
    CONSTRAINT "PK_AspNetUserLogins" PRIMARY KEY ("LoginProvider", "ProviderKey"),
    CONSTRAINT "FK_AspNetUserLogins_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);

CREATE TABLE "AspNetUserTokens" (
    "UserId" TEXT NOT NULL,
    "LoginProvider" TEXT NOT NULL,
    "Name" TEXT NOT NULL,
    "Value" TEXT NULL,
    CONSTRAINT "PK_AspNetUserTokens" PRIMARY KEY ("UserId", "LoginProvider", "Name"),
    CONSTRAINT "FK_AspNetUserTokens_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE
);

CREATE INDEX "IX_Revisions_AuthorId" ON "Revisions" ("AuthorId");

CREATE INDEX "IX_AspNetUserClaims_UserId" ON "AspNetUserClaims" ("UserId");

CREATE INDEX "IX_AspNetUserLogins_UserId" ON "AspNetUserLogins" ("UserId");

CREATE INDEX "EmailIndex" ON "AspNetUsers" ("NormalizedEmail");

CREATE UNIQUE INDEX "UserNameIndex" ON "AspNetUsers" ("NormalizedUserName");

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
    CONSTRAINT "FK_Revisions_AspNetUsers_AuthorId" FOREIGN KEY ("AuthorId") REFERENCES "AspNetUsers" ("Id"),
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
CREATE INDEX "IX_Revisions_AuthorId" ON "Revisions" ("AuthorId");

CREATE INDEX "IX_Revisions_BaseRevisionId" ON "Revisions" ("BaseRevisionId");

CREATE UNIQUE INDEX "IX_Revisions_DraftKey" ON "Revisions" ("DraftKey") WHERE DraftKey IS NOT NULL;

CREATE INDEX "IX_Revisions_PublishedAtUtc" ON "Revisions" ("PublishedAtUtc") WHERE PublishedAtUtc IS NOT NULL;

CREATE INDEX "IX_Revisions_RestoredFromId" ON "Revisions" ("RestoredFromId");

COMMIT;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261216002831_AddAdministrativeIdentity', '10.0.16');

