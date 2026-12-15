using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BakedWithLove.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCatalogPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Photos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StorageKey = table.Column<string>(type: "TEXT", nullable: false),
                    Format = table.Column<string>(type: "TEXT", nullable: false),
                    Width = table.Column<int>(type: "INTEGER", nullable: false),
                    Height = table.Column<int>(type: "INTEGER", nullable: false),
                    SizeBytes = table.Column<long>(type: "INTEGER", nullable: false),
                    Validated = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Photos", x => x.Id);
                    table.CheckConstraint("CK_Photo_Size", "Width > 0 AND Height > 0 AND SizeBytes > 0");
                    table.CheckConstraint("CK_Photo_Storage", "length(trim(StorageKey)) > 0 AND length(trim(Format)) > 0");
                    table.CheckConstraint("CK_Photo_Validated", "Validated IN (0,1)");
                });

            migrationBuilder.CreateTable(
                name: "Products",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                    table.CheckConstraint("CK_Product_Id", "Id <> '00000000-0000-0000-0000-000000000000'");
                });

            migrationBuilder.CreateTable(
                name: "Revisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    BaseRevisionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RestoredFromId = table.Column<Guid>(type: "TEXT", nullable: true),
                    AuthorId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DraftVersion = table.Column<long>(type: "INTEGER", nullable: false),
                    MiddayStarts = table.Column<int>(type: "INTEGER", nullable: false),
                    AfternoonStarts = table.Column<int>(type: "INTEGER", nullable: false),
                    DraftKey = table.Column<int>(type: "INTEGER", nullable: true, computedColumnSql: "CASE WHEN PublishedAtUtc IS NULL THEN 1 END")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Revisions", x => x.Id);
                    table.CheckConstraint("CK_Revision_Author", "length(trim(AuthorId)) > 0");
                    table.CheckConstraint("CK_Revision_Cuts", "typeof(MiddayStarts) = 'integer' AND typeof(AfternoonStarts) = 'integer' AND MiddayStarts >= 0 AND MiddayStarts < AfternoonStarts AND AfternoonStarts < 1440");
                    table.CheckConstraint("CK_Revision_Date", "PublishedAtUtc >= CreatedAtUtc");
                    table.CheckConstraint("CK_Revision_Source", "Id <> BaseRevisionId AND Id <> RestoredFromId");
                    table.CheckConstraint("CK_Revision_Version", "typeof(DraftVersion) = 'integer' AND DraftVersion >= 0");
                    table.ForeignKey(
                        name: "FK_Revisions_Revisions_BaseRevisionId",
                        column: x => x.BaseRevisionId,
                        principalTable: "Revisions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Revisions_Revisions_RestoredFromId",
                        column: x => x.RestoredFromId,
                        principalTable: "Revisions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Slots",
                columns: table => new
                {
                    Code = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Slots", x => x.Code);
                    table.CheckConstraint("CK_Slot_Code", "Code IN ('Morning','Midday','Afternoon')");
                });

            migrationBuilder.CreateTable(
                name: "Availabilities",
                columns: table => new
                {
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Status = table.Column<string>(type: "TEXT", nullable: false),
                    StockVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Availabilities", x => x.ProductId);
                    table.CheckConstraint("CK_Stock_Status", "Status IN ('Available','SoldOut')");
                    table.CheckConstraint("CK_Stock_Version", "typeof(StockVersion) = 'integer' AND StockVersion >= 0");
                    table.ForeignKey(
                        name: "FK_Availabilities_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductEntries",
                columns: table => new
                {
                    RevisionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: false),
                    Category = table.Column<string>(type: "TEXT", nullable: false),
                    PriceCop = table.Column<int>(type: "INTEGER", nullable: true),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Visibility = table.Column<string>(type: "TEXT", nullable: false),
                    InitialAvailability = table.Column<string>(type: "TEXT", nullable: true),
                    PhotoId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Alt = table.Column<string>(type: "TEXT", nullable: true),
                    Ingredients = table.Column<string>(type: "TEXT", nullable: true),
                    Allergens = table.Column<string>(type: "TEXT", nullable: true),
                    Vegetarian = table.Column<bool>(type: "INTEGER", nullable: true),
                    Vegan = table.Column<bool>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductEntries", x => new { x.RevisionId, x.ProductId });
                    table.CheckConstraint("CK_Entry_Category", "Category IN ('Breakfast','MorningDesserts','Lunch','AfternoonDesserts','Drinks')");
                    table.CheckConstraint("CK_Entry_Diet", "Vegetarian IN (0,1) AND Vegan IN (0,1)");
                    table.CheckConstraint("CK_Entry_Initial", "InitialAvailability IN ('Available','SoldOut')");
                    table.CheckConstraint("CK_Entry_Position", "typeof(Position) = 'integer' AND Position >= 0");
                    table.CheckConstraint("CK_Entry_Price", "PriceCop IS NULL OR (typeof(PriceCop) = 'integer' AND PriceCop BETWEEN 0 AND 2147483647)");
                    table.CheckConstraint("CK_Entry_Visibility", "Visibility IN ('Included','Retired')");
                    table.ForeignKey(
                        name: "FK_ProductEntries_Photos_PhotoId",
                        column: x => x.PhotoId,
                        principalTable: "Photos",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_ProductEntries_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductEntries_Revisions_RevisionId",
                        column: x => x.RevisionId,
                        principalTable: "Revisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SiteState",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    PublishedRevisionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DraftRevisionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Sequence = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteState", x => x.Id);
                    table.CheckConstraint("CK_State_Distinct", "PublishedRevisionId <> DraftRevisionId");
                    table.CheckConstraint("CK_State_One", "Id = 1");
                    table.CheckConstraint("CK_State_Sequence", "typeof(Sequence) = 'integer' AND Sequence >= 0");
                    table.ForeignKey(
                        name: "FK_SiteState_Revisions_DraftRevisionId",
                        column: x => x.DraftRevisionId,
                        principalTable: "Revisions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_SiteState_Revisions_PublishedRevisionId",
                        column: x => x.PublishedRevisionId,
                        principalTable: "Revisions",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SpecialDays",
                columns: table => new
                {
                    LocalDate = table.Column<string>(type: "TEXT", nullable: false),
                    RevisionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Closed = table.Column<bool>(type: "INTEGER", nullable: false),
                    Opens = table.Column<int>(type: "INTEGER", nullable: true),
                    Closes = table.Column<int>(type: "INTEGER", nullable: true),
                    MiddayStarts = table.Column<int>(type: "INTEGER", nullable: true),
                    AfternoonStarts = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SpecialDays", x => new { x.RevisionId, x.LocalDate });
                    table.CheckConstraint("CK_Special_Change", "(Closed = 1 AND Opens IS NULL AND MiddayStarts IS NULL AND AfternoonStarts IS NULL) OR (Closed = 0 AND (Opens IS NOT NULL OR MiddayStarts IS NOT NULL OR AfternoonStarts IS NOT NULL))");
                    table.CheckConstraint("CK_Special_Cuts", "(MiddayStarts IS NULL OR (typeof(MiddayStarts) = 'integer' AND MiddayStarts BETWEEN 0 AND 1439)) AND (AfternoonStarts IS NULL OR (typeof(AfternoonStarts) = 'integer' AND AfternoonStarts BETWEEN 0 AND 1439)) AND MiddayStarts < AfternoonStarts");
                    table.CheckConstraint("CK_Special_Date", "length(LocalDate) = 10 AND substr(LocalDate,1,4) <> '0000' AND date(LocalDate,'+0 days') IS LocalDate");
                    table.CheckConstraint("CK_Special_Hours", "(Opens IS NULL AND Closes IS NULL) OR (typeof(Opens) = 'integer' AND typeof(Closes) = 'integer' AND Opens >= 0 AND Opens < Closes AND Closes < 1440)");
                    table.ForeignKey(
                        name: "FK_SpecialDays_Revisions_RevisionId",
                        column: x => x.RevisionId,
                        principalTable: "Revisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WeeklyDays",
                columns: table => new
                {
                    Weekday = table.Column<int>(type: "INTEGER", nullable: false),
                    RevisionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Opens = table.Column<int>(type: "INTEGER", nullable: true),
                    Closes = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WeeklyDays", x => new { x.RevisionId, x.Weekday });
                    table.CheckConstraint("CK_Week_Day", "typeof(Weekday) = 'integer' AND Weekday BETWEEN 0 AND 6");
                    table.CheckConstraint("CK_Week_Hours", "(Opens IS NULL AND Closes IS NULL) OR (typeof(Opens) = 'integer' AND typeof(Closes) = 'integer' AND Opens >= 0 AND Opens < Closes AND Closes < 1440)");
                    table.ForeignKey(
                        name: "FK_WeeklyDays_Revisions_RevisionId",
                        column: x => x.RevisionId,
                        principalTable: "Revisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProductSlots",
                columns: table => new
                {
                    RevisionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Slot = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductSlots", x => new { x.RevisionId, x.ProductId, x.Slot });
                    table.ForeignKey(
                        name: "FK_ProductSlots_ProductEntries_RevisionId_ProductId",
                        columns: x => new { x.RevisionId, x.ProductId },
                        principalTable: "ProductEntries",
                        principalColumns: new[] { "RevisionId", "ProductId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProductSlots_Slots_Slot",
                        column: x => x.Slot,
                        principalTable: "Slots",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "SiteState",
                columns: new[] { "Id", "DraftRevisionId", "PublishedRevisionId", "Sequence" },
                values: new object[] { 1, null, null, 0L });

            migrationBuilder.InsertData(
                table: "Slots",
                column: "Code",
                values: new object[]
                {
                    "Afternoon",
                    "Midday",
                    "Morning"
                });

            migrationBuilder.CreateIndex(
                name: "IX_Photos_StorageKey",
                table: "Photos",
                column: "StorageKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductEntries_PhotoId",
                table: "ProductEntries",
                column: "PhotoId",
                filter: "PhotoId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ProductEntries_ProductId",
                table: "ProductEntries",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductSlots_Slot_RevisionId",
                table: "ProductSlots",
                columns: new[] { "Slot", "RevisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_Revisions_BaseRevisionId",
                table: "Revisions",
                column: "BaseRevisionId");

            migrationBuilder.CreateIndex(
                name: "IX_Revisions_DraftKey",
                table: "Revisions",
                column: "DraftKey",
                unique: true,
                filter: "DraftKey IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Revisions_PublishedAtUtc",
                table: "Revisions",
                column: "PublishedAtUtc",
                filter: "PublishedAtUtc IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Revisions_RestoredFromId",
                table: "Revisions",
                column: "RestoredFromId");

            foreach (var guard in InitialGuards())
                migrationBuilder.Sql(guard.Sql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var guard in InitialGuards())
                migrationBuilder.Sql($"DROP TRIGGER IF EXISTS {guard.Name};");

            migrationBuilder.DropTable(
                name: "Availabilities");

            migrationBuilder.DropTable(
                name: "ProductSlots");

            migrationBuilder.DropTable(
                name: "SiteState");

            migrationBuilder.DropTable(
                name: "SpecialDays");

            migrationBuilder.DropTable(
                name: "WeeklyDays");

            migrationBuilder.DropTable(
                name: "ProductEntries");

            migrationBuilder.DropTable(
                name: "Slots");

            migrationBuilder.DropTable(
                name: "Photos");

            migrationBuilder.DropTable(
                name: "Products");

            migrationBuilder.DropTable(
                name: "Revisions");
        }

        // Esta versión debe poder reproducirse aunque cambien las protecciones del modelo actual.
        private static System.Collections.Generic.IEnumerable<(string Name, string Sql)> InitialGuards()
        {
            yield return Guard("SiteState", "DELETE", "1");
            yield return Guard("SiteState", "INSERT", "EXISTS (SELECT 1 FROM SiteState)");
            yield return Guard("SiteState", "UPDATE", """
                NEW.Sequence < OLD.Sequence
                OR EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.PublishedRevisionId AND PublishedAtUtc IS NULL)
                OR EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.DraftRevisionId AND PublishedAtUtc IS NOT NULL)
                """);

            yield return Guard("Revisions", "UPDATE", """
                OLD.PublishedAtUtc IS NOT NULL OR NEW.Id <> OLD.Id
                OR (NEW.PublishedAtUtc IS NOT NULL AND EXISTS (SELECT 1 FROM SiteState WHERE DraftRevisionId = OLD.Id))
                """);
            yield return Guard("Revisions", "DELETE", "OLD.PublishedAtUtc IS NOT NULL");
            yield return Guard("Revisions", "INSERT", "EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.Id)");

            foreach (var table in new[] { "ProductEntries", "ProductSlots", "WeeklyDays", "SpecialDays" })
            {
                const string wasPublished = "EXISTS (SELECT 1 FROM Revisions WHERE Id = OLD.RevisionId AND PublishedAtUtc IS NOT NULL)";
                const string isPublished = "EXISTS (SELECT 1 FROM Revisions WHERE Id = NEW.RevisionId AND PublishedAtUtc IS NOT NULL)";
                yield return Guard(table, "INSERT", isPublished);
                yield return Guard(table, "UPDATE", wasPublished + " OR " + isPublished);
                yield return Guard(table, "DELETE", wasPublished);
            }

            const string referenced = """
                EXISTS (SELECT 1 FROM ProductEntries e JOIN Revisions r ON r.Id = e.RevisionId
                        WHERE e.PhotoId = OLD.Id AND r.PublishedAtUtc IS NOT NULL)
                """;
            yield return Guard("Photos", "UPDATE", "NEW.Id <> OLD.Id OR " + referenced);
            yield return Guard("Photos", "INSERT", referenced.Replace("OLD.Id", "NEW.Id"));
        }

        private static (string Name, string Sql) Guard(string table, string action, string condition) =>
            ($"guard_{table}_{action}", $"""
            CREATE TRIGGER guard_{table}_{action} BEFORE {action} ON {table}
            WHEN {condition}
            BEGIN
                SELECT RAISE(ABORT, 'protected {table}');
            END;
            """);
    }
}
