BEGIN TRANSACTION;
CREATE TABLE main.bwl_IdentityGuard (
    foreign_keys_required INTEGER NOT NULL DEFAULT 1,
    invalid_references INTEGER NOT NULL DEFAULT 1,
    unknown_author INTEGER NOT NULL DEFAULT 1,
    unexpected_trigger INTEGER NOT NULL DEFAULT 1,
    catalog_changed INTEGER NOT NULL DEFAULT 1
);

INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (foreign_keys_required)
SELECT NULL WHERE (SELECT foreign_keys FROM pragma_foreign_keys) IS NOT 1;
INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (invalid_references)
SELECT NULL WHERE EXISTS (SELECT 1 FROM pragma_foreign_key_check);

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

INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (unknown_author)
SELECT NULL WHERE EXISTS (
    SELECT 1 FROM main.Revisions r
    WHERE NOT EXISTS (SELECT 1 FROM main.AspNetUsers u WHERE u.Id = r.AuthorId)
);

CREATE INDEX "IX_AspNetUserClaims_UserId" ON "AspNetUserClaims" ("UserId");

CREATE INDEX "IX_AspNetUserLogins_UserId" ON "AspNetUserLogins" ("UserId");

CREATE INDEX "EmailIndex" ON "AspNetUsers" ("NormalizedEmail");

CREATE UNIQUE INDEX "UserNameIndex" ON "AspNetUsers" ("NormalizedUserName");

CREATE TEMP TABLE bwl_Revisions AS SELECT * FROM main.Revisions;

CREATE TEMP TABLE bwl_SiteState AS SELECT * FROM main.SiteState;

CREATE TEMP TABLE bwl_ProductEntries AS SELECT * FROM main.ProductEntries;

CREATE TEMP TABLE bwl_ProductSlots AS SELECT * FROM main.ProductSlots;

CREATE TEMP TABLE bwl_WeeklyDays AS SELECT * FROM main.WeeklyDays;

CREATE TEMP TABLE bwl_SpecialDays AS SELECT * FROM main.SpecialDays;

DROP TRIGGER main.guard_SiteState_DELETE;

DROP TRIGGER main.guard_SiteState_INSERT;

DROP TRIGGER main.guard_SiteState_UPDATE;

DROP TRIGGER main.guard_Revisions_UPDATE;

DROP TRIGGER main.guard_Revisions_DELETE;

DROP TRIGGER main.guard_Revisions_INSERT;

DROP TRIGGER main.guard_ProductEntries_INSERT;

DROP TRIGGER main.guard_ProductEntries_UPDATE;

DROP TRIGGER main.guard_ProductEntries_DELETE;

DROP TRIGGER main.guard_ProductSlots_INSERT;

DROP TRIGGER main.guard_ProductSlots_UPDATE;

DROP TRIGGER main.guard_ProductSlots_DELETE;

DROP TRIGGER main.guard_WeeklyDays_INSERT;

DROP TRIGGER main.guard_WeeklyDays_UPDATE;

DROP TRIGGER main.guard_WeeklyDays_DELETE;

DROP TRIGGER main.guard_SpecialDays_INSERT;

DROP TRIGGER main.guard_SpecialDays_UPDATE;

DROP TRIGGER main.guard_SpecialDays_DELETE;

DROP TRIGGER main.guard_Photos_UPDATE;

DROP TRIGGER main.guard_Photos_INSERT;

INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (unexpected_trigger)
SELECT NULL WHERE EXISTS (
    SELECT 1 FROM main.sqlite_schema WHERE type = 'trigger'
    AND tbl_name IN ('Revisions','SiteState','ProductEntries','ProductSlots','WeeklyDays','SpecialDays','Photos')
);
UPDATE main.SiteState SET PublishedRevisionId = NULL, DraftRevisionId = NULL;

DELETE FROM main.SpecialDays;

DELETE FROM main.WeeklyDays;

DELETE FROM main.ProductSlots;

DELETE FROM main.ProductEntries;

DELETE FROM main.Revisions;
DROP TABLE main.Revisions;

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
    CONSTRAINT FK_Revisions_AspNetUsers_AuthorId FOREIGN KEY (AuthorId) REFERENCES AspNetUsers (Id) ON DELETE NO ACTION,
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

CREATE INDEX IX_Revisions_AuthorId ON Revisions (AuthorId);

INSERT INTO main.ProductEntries SELECT * FROM temp.bwl_ProductEntries;

INSERT INTO main.ProductSlots SELECT * FROM temp.bwl_ProductSlots;

INSERT INTO main.WeeklyDays SELECT * FROM temp.bwl_WeeklyDays;

INSERT INTO main.SpecialDays SELECT * FROM temp.bwl_SpecialDays;

UPDATE main.SiteState
SET (PublishedRevisionId, DraftRevisionId) =
    (SELECT PublishedRevisionId, DraftRevisionId FROM temp.bwl_SiteState WHERE Id = 1);

INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (catalog_changed)
SELECT NULL WHERE EXISTS (SELECT * FROM temp.bwl_Revisions EXCEPT SELECT * FROM main.Revisions)
               OR EXISTS (SELECT * FROM main.Revisions EXCEPT SELECT * FROM temp.bwl_Revisions);
DROP TABLE temp.bwl_Revisions;

INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (catalog_changed)
SELECT NULL WHERE EXISTS (SELECT * FROM temp.bwl_SiteState EXCEPT SELECT * FROM main.SiteState)
               OR EXISTS (SELECT * FROM main.SiteState EXCEPT SELECT * FROM temp.bwl_SiteState);
DROP TABLE temp.bwl_SiteState;

INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (catalog_changed)
SELECT NULL WHERE EXISTS (SELECT * FROM temp.bwl_ProductEntries EXCEPT SELECT * FROM main.ProductEntries)
               OR EXISTS (SELECT * FROM main.ProductEntries EXCEPT SELECT * FROM temp.bwl_ProductEntries);
DROP TABLE temp.bwl_ProductEntries;

INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (catalog_changed)
SELECT NULL WHERE EXISTS (SELECT * FROM temp.bwl_ProductSlots EXCEPT SELECT * FROM main.ProductSlots)
               OR EXISTS (SELECT * FROM main.ProductSlots EXCEPT SELECT * FROM temp.bwl_ProductSlots);
DROP TABLE temp.bwl_ProductSlots;

INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (catalog_changed)
SELECT NULL WHERE EXISTS (SELECT * FROM temp.bwl_WeeklyDays EXCEPT SELECT * FROM main.WeeklyDays)
               OR EXISTS (SELECT * FROM main.WeeklyDays EXCEPT SELECT * FROM temp.bwl_WeeklyDays);
DROP TABLE temp.bwl_WeeklyDays;

INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (catalog_changed)
SELECT NULL WHERE EXISTS (SELECT * FROM temp.bwl_SpecialDays EXCEPT SELECT * FROM main.SpecialDays)
               OR EXISTS (SELECT * FROM main.SpecialDays EXCEPT SELECT * FROM temp.bwl_SpecialDays);
DROP TABLE temp.bwl_SpecialDays;

CREATE TRIGGER guard_SiteState_DELETE BEFORE DELETE ON SiteState
WHEN 1
BEGIN
    SELECT RAISE(ABORT, 'protected SiteState');
END;

CREATE TRIGGER guard_SiteState_INSERT BEFORE INSERT ON SiteState
WHEN EXISTS (SELECT 1 FROM SiteState)
BEGIN
    SELECT RAISE(ABORT, 'protected SiteState');
END;

CREATE TRIGGER guard_SiteState_UPDATE BEFORE UPDATE ON SiteState
WHEN NEW.Sequence < OLD.Sequence
OR EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.PublishedRevisionId AND PublishedAtUtc IS NULL)
OR EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.DraftRevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected SiteState');
END;

CREATE TRIGGER guard_Revisions_UPDATE BEFORE UPDATE ON Revisions
WHEN OLD.PublishedAtUtc IS NOT NULL OR NEW.Id <> OLD.Id
OR (NEW.PublishedAtUtc IS NOT NULL AND EXISTS (SELECT 1 FROM SiteState WHERE DraftRevisionId = OLD.Id))
BEGIN
    SELECT RAISE(ABORT, 'protected Revisions');
END;

CREATE TRIGGER guard_Revisions_DELETE BEFORE DELETE ON Revisions
WHEN OLD.PublishedAtUtc IS NOT NULL
BEGIN
    SELECT RAISE(ABORT, 'protected Revisions');
END;

CREATE TRIGGER guard_Revisions_INSERT BEFORE INSERT ON Revisions
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.Id)
BEGIN
    SELECT RAISE(ABORT, 'protected Revisions');
END;

CREATE TRIGGER guard_ProductEntries_INSERT BEFORE INSERT ON ProductEntries
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected ProductEntries');
END;

CREATE TRIGGER guard_ProductEntries_UPDATE BEFORE UPDATE ON ProductEntries
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = OLD.RevisionId AND PublishedAtUtc IS NOT NULL) OR EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected ProductEntries');
END;

CREATE TRIGGER guard_ProductEntries_DELETE BEFORE DELETE ON ProductEntries
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = OLD.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected ProductEntries');
END;

CREATE TRIGGER guard_ProductSlots_INSERT BEFORE INSERT ON ProductSlots
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected ProductSlots');
END;

CREATE TRIGGER guard_ProductSlots_UPDATE BEFORE UPDATE ON ProductSlots
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = OLD.RevisionId AND PublishedAtUtc IS NOT NULL) OR EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected ProductSlots');
END;

CREATE TRIGGER guard_ProductSlots_DELETE BEFORE DELETE ON ProductSlots
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = OLD.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected ProductSlots');
END;

CREATE TRIGGER guard_WeeklyDays_INSERT BEFORE INSERT ON WeeklyDays
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected WeeklyDays');
END;

CREATE TRIGGER guard_WeeklyDays_UPDATE BEFORE UPDATE ON WeeklyDays
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = OLD.RevisionId AND PublishedAtUtc IS NOT NULL) OR EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected WeeklyDays');
END;

CREATE TRIGGER guard_WeeklyDays_DELETE BEFORE DELETE ON WeeklyDays
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = OLD.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected WeeklyDays');
END;

CREATE TRIGGER guard_SpecialDays_INSERT BEFORE INSERT ON SpecialDays
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected SpecialDays');
END;

CREATE TRIGGER guard_SpecialDays_UPDATE BEFORE UPDATE ON SpecialDays
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = OLD.RevisionId AND PublishedAtUtc IS NOT NULL) OR EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected SpecialDays');
END;

CREATE TRIGGER guard_SpecialDays_DELETE BEFORE DELETE ON SpecialDays
WHEN EXISTS (SELECT 1 FROM Revisions WHERE Id = OLD.RevisionId AND PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected SpecialDays');
END;

CREATE TRIGGER guard_Photos_UPDATE BEFORE UPDATE ON Photos
WHEN NEW.Id <> OLD.Id OR EXISTS (SELECT 1 FROM ProductEntries e JOIN Revisions r ON r.Id = e.RevisionId
        WHERE e.PhotoId = OLD.Id AND r.PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected Photos');
END;

CREATE TRIGGER guard_Photos_INSERT BEFORE INSERT ON Photos
WHEN EXISTS (SELECT 1 FROM ProductEntries e JOIN Revisions r ON r.Id = e.RevisionId
        WHERE e.PhotoId = NEW.Id AND r.PublishedAtUtc IS NOT NULL)
BEGIN
    SELECT RAISE(ABORT, 'protected Photos');
END;

INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (foreign_keys_required)
SELECT NULL WHERE (SELECT foreign_keys FROM pragma_foreign_keys) IS NOT 1;
INSERT OR ROLLBACK INTO main.bwl_IdentityGuard (invalid_references)
SELECT NULL WHERE EXISTS (SELECT 1 FROM pragma_foreign_key_check);

DROP TABLE main.bwl_IdentityGuard;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261216002831_AddAdministrativeIdentity', '10.0.16');

COMMIT;

