using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BakedWithLove.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddAdministrativeSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdministrativeSessions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "TEXT", nullable: false),
                    UserId = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    ExpiresAtUtc = table.Column<long>(type: "INTEGER", nullable: false),
                    RevokedAtUtc = table.Column<long>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdministrativeSessions", x => x.Id);
                    table.CheckConstraint("CK_Sessions_Id", "typeof(Id) = 'text' AND length(Id) = 64 AND length(CAST(Id AS BLOB)) = 64 AND Id NOT GLOB '*[^0-9a-f]*'");
                    table.CheckConstraint("CK_Sessions_Lifetime", "typeof(CreatedAtUtc) = 'integer' AND typeof(ExpiresAtUtc) = 'integer' AND ExpiresAtUtc > CreatedAtUtc");
                    table.CheckConstraint("CK_Sessions_Revocation", "RevokedAtUtc IS NULL OR (typeof(RevokedAtUtc) = 'integer' AND RevokedAtUtc >= CreatedAtUtc)");
                    table.ForeignKey(
                        name: "FK_AdministrativeSessions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdministrativeSessions_ExpiresAtUtc",
                table: "AdministrativeSessions",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_AdministrativeSessions_UserId",
                table: "AdministrativeSessions",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdministrativeSessions");
        }
    }
}
