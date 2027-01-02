using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Entscheidungsspiel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EntscheidetPlatz",
                table: "Spiele",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IstEntscheidungsHinspiel",
                table: "Spiele",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "NeutralerSpielort",
                table: "Spiele",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Entscheidungsspielregeln",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RankingRegelSetId = table.Column<int>(type: "integer", nullable: false),
                    Anlass = table.Column<int>(type: "integer", nullable: false),
                    Format = table.Column<int>(type: "integer", nullable: false),
                    Spielort = table.Column<int>(type: "integer", nullable: false),
                    RemisErlaubt = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Entscheidungsspielregeln", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Entscheidungsspielregeln_RankingRegelSets_RankingRegelSetId",
                        column: x => x.RankingRegelSetId,
                        principalTable: "RankingRegelSets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Entscheidungsspielregeln_RankingRegelSetId_Anlass",
                table: "Entscheidungsspielregeln",
                columns: new[] { "RankingRegelSetId", "Anlass" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Entscheidungsspielregeln");

            migrationBuilder.DropColumn(
                name: "EntscheidetPlatz",
                table: "Spiele");

            migrationBuilder.DropColumn(
                name: "IstEntscheidungsHinspiel",
                table: "Spiele");

            migrationBuilder.DropColumn(
                name: "NeutralerSpielort",
                table: "Spiele");
        }
    }
}
