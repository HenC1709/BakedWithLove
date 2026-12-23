using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BakedWithLove.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCommercialOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Operations",
                columns: table => new
                {
                    AuthorId = table.Column<string>(type: "TEXT", nullable: false),
                    OperationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", nullable: true),
                    NormalizationVersion = table.Column<int>(type: "INTEGER", nullable: true),
                    Fingerprint = table.Column<byte[]>(type: "BLOB", nullable: true),
                    StatusCode = table.Column<int>(type: "INTEGER", nullable: true),
                    ResultJson = table.Column<string>(type: "TEXT", nullable: true),
                    ConfirmedAtUtc = table.Column<long>(type: "INTEGER", nullable: true),
                    ExpiresAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    ClearedAtUtc = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Operations", x => new { x.AuthorId, x.OperationId });
                    table.CheckConstraint("CK_Operations_Author", "length(trim(AuthorId)) > 0");
                    table.CheckConstraint("CK_Operations_Expiry", "typeof(ExpiresAtUtc) = 'integer' AND ExpiresAtUtc BETWEEN 604800 AND 253402300799");
                    table.CheckConstraint("CK_Operations_Id", "length(CAST(OperationId AS BLOB)) = 36 AND length(replace(OperationId, '-', '')) = 32\nAND OperationId GLOB '????????-????-????-????-????????????'\nAND OperationId NOT GLOB '*[^0-9A-F-]*' AND OperationId <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("CK_Operations_Result", "(ClearedAtUtc IS NULL\n AND typeof(ConfirmedAtUtc) = 'integer' AND ConfirmedAtUtc = ExpiresAtUtc - 604800\n AND typeof(Kind) = 'text' AND length(trim(Kind)) > 0\n AND typeof(NormalizationVersion) = 'integer' AND NormalizationVersion BETWEEN 1 AND 2147483647\n AND typeof(Fingerprint) = 'blob' AND length(Fingerprint) = 32\n AND typeof(StatusCode) = 'integer'\n AND ((StatusCode = 204 AND ResultJson IS NULL)\n      OR (StatusCode IN (200,201) AND typeof(ResultJson) = 'text'\n          AND CASE WHEN json_valid(ResultJson) THEN json_type(ResultJson) = 'object' ELSE 0 END)))\nOR\n(typeof(ClearedAtUtc) = 'integer' AND ClearedAtUtc BETWEEN ExpiresAtUtc AND 253402300799\n AND ConfirmedAtUtc IS NULL AND Kind IS NULL AND NormalizationVersion IS NULL\n AND Fingerprint IS NULL AND StatusCode IS NULL AND ResultJson IS NULL)");
                    table.ForeignKey(
                        name: "FK_Operations_AspNetUsers_AuthorId",
                        column: x => x.AuthorId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "StockBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    AuthorId = table.Column<string>(type: "TEXT", nullable: false),
                    OperationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RevisionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Sequence = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    ReversesBatchId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockBatches", x => x.Id);
                    table.CheckConstraint("CK_StockBatches_Date", "typeof(CreatedAtUtc) = 'integer' AND CreatedAtUtc BETWEEN 0 AND 253402300799");
                    table.CheckConstraint("CK_StockBatches_Id", "length(CAST(Id AS BLOB)) = 36 AND length(replace(Id, '-', '')) = 32\nAND Id GLOB '????????-????-????-????-????????????'\nAND Id NOT GLOB '*[^0-9A-F-]*' AND Id <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("CK_StockBatches_Reversal", "ReversesBatchId IS NULL OR Id <> ReversesBatchId");
                    table.CheckConstraint("CK_StockBatches_Sequence", "typeof(Sequence) = 'integer' AND Sequence > 0");
                    table.ForeignKey(
                        name: "FK_StockBatches_Operations_AuthorId_OperationId",
                        columns: x => new { x.AuthorId, x.OperationId },
                        principalTable: "Operations",
                        principalColumns: new[] { "AuthorId", "OperationId" });
                    table.ForeignKey(
                        name: "FK_StockBatches_Revisions_RevisionId",
                        column: x => x.RevisionId,
                        principalTable: "Revisions",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StockBatches_StockBatches_ReversesBatchId",
                        column: x => x.ReversesBatchId,
                        principalTable: "StockBatches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "StockChanges",
                columns: table => new
                {
                    BatchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProductId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PreviousStatus = table.Column<string>(type: "TEXT", nullable: false),
                    NewStatus = table.Column<string>(type: "TEXT", nullable: false),
                    ResultingVersion = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockChanges", x => new { x.BatchId, x.ProductId });
                    table.CheckConstraint("CK_StockChanges_States", "PreviousStatus IN ('Available','SoldOut') AND NewStatus IN ('Available','SoldOut')");
                    table.CheckConstraint("CK_StockChanges_Version", "typeof(ResultingVersion) = 'integer' AND ResultingVersion > 0");
                    table.ForeignKey(
                        name: "FK_StockChanges_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_StockChanges_StockBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "StockBatches",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Operations_ExpiresAtUtc",
                table: "Operations",
                column: "ExpiresAtUtc",
                filter: "ClearedAtUtc IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockBatches_AuthorId_CreatedAtUtc",
                table: "StockBatches",
                columns: new[] { "AuthorId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StockBatches_AuthorId_OperationId",
                table: "StockBatches",
                columns: new[] { "AuthorId", "OperationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockBatches_ReversesBatchId",
                table: "StockBatches",
                column: "ReversesBatchId",
                unique: true,
                filter: "ReversesBatchId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_StockBatches_RevisionId",
                table: "StockBatches",
                column: "RevisionId");

            migrationBuilder.CreateIndex(
                name: "IX_StockBatches_Sequence",
                table: "StockBatches",
                column: "Sequence",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockChanges_ProductId_ResultingVersion",
                table: "StockChanges",
                columns: new[] { "ProductId", "ResultingVersion" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockChanges");

            migrationBuilder.DropTable(
                name: "StockBatches");

            migrationBuilder.DropTable(
                name: "Operations");
        }
    }
}
