using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class QuotenEindeutig : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Doppelte aus gleichzeitigem Speichern (#866): Je Kontingent bleibt die zuletzt angelegte Zeile. PARTITION BY
            // fasst NULL zusammen.
            DoppelteLoeschen(migrationBuilder, "VerbandsQuoten", "\"TurnierInstanzId\", \"VerbandId\"");
            DoppelteLoeschen(migrationBuilder, "LandesQuoten", "\"TurnierInstanzId\", \"LandId\", \"Spielklasse\", \"AbPlatz\", \"Pokalsieger\"");

            migrationBuilder.DropIndex(
                name: "IX_VerbandsQuoten_TurnierInstanzId",
                table: "VerbandsQuoten");

            migrationBuilder.DropIndex(
                name: "IX_LandesQuoten_TurnierInstanzId",
                table: "LandesQuoten");

            migrationBuilder.CreateIndex(
                name: "IX_VerbandsQuoten_TurnierInstanzId_VerbandId",
                table: "VerbandsQuoten",
                columns: new[] { "TurnierInstanzId", "VerbandId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LandesQuoten_TurnierInstanzId_LandId_Spielklasse_AbPlatz_Po~",
                table: "LandesQuoten",
                columns: new[] { "TurnierInstanzId", "LandId", "Spielklasse", "AbPlatz", "Pokalsieger" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        private static void DoppelteLoeschen(MigrationBuilder migrationBuilder, string tabelle, string schluessel) =>
            migrationBuilder.Sql($"""
                DELETE FROM "{tabelle}" WHERE "Id" IN (
                    SELECT "Id" FROM (
                        SELECT "Id", row_number() OVER (PARTITION BY {schluessel} ORDER BY "Id" DESC) AS nummer
                        FROM "{tabelle}") AS nummeriert
                    WHERE nummer > 1);
                """);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_VerbandsQuoten_TurnierInstanzId_VerbandId",
                table: "VerbandsQuoten");

            migrationBuilder.DropIndex(
                name: "IX_LandesQuoten_TurnierInstanzId_LandId_Spielklasse_AbPlatz_Po~",
                table: "LandesQuoten");

            migrationBuilder.CreateIndex(
                name: "IX_VerbandsQuoten_TurnierInstanzId",
                table: "VerbandsQuoten",
                column: "TurnierInstanzId");

            migrationBuilder.CreateIndex(
                name: "IX_LandesQuoten_TurnierInstanzId",
                table: "LandesQuoten",
                column: "TurnierInstanzId");
        }
    }
}
