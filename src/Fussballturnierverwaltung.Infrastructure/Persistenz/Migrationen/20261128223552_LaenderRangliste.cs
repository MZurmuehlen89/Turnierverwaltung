using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class LaenderRangliste : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Art",
                table: "Ranglisten",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "LandRanglistenEintraege",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RanglisteId = table.Column<int>(type: "integer", nullable: false),
                    LandId = table.Column<int>(type: "integer", nullable: false),
                    Rang = table.Column<int>(type: "integer", nullable: false),
                    Punkte = table.Column<decimal>(type: "numeric(9,3)", precision: 9, scale: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LandRanglistenEintraege", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LandRanglistenEintraege_Laender_LandId",
                        column: x => x.LandId,
                        principalTable: "Laender",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LandRanglistenEintraege_Ranglisten_RanglisteId",
                        column: x => x.RanglisteId,
                        principalTable: "Ranglisten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LandRanglistenEintraege_LandId",
                table: "LandRanglistenEintraege",
                column: "LandId");

            migrationBuilder.CreateIndex(
                name: "IX_LandRanglistenEintraege_RanglisteId_LandId",
                table: "LandRanglistenEintraege",
                columns: new[] { "RanglisteId", "LandId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LandRanglistenEintraege");

            migrationBuilder.DropColumn(
                name: "Art",
                table: "Ranglisten");
        }
    }
}
