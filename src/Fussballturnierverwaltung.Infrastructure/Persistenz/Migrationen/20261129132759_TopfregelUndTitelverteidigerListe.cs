using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class TopfregelUndTitelverteidigerListe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LaenderRanglisteId",
                table: "TurnierRunden",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MeisterTopLaenderAnzahl",
                table: "TurnierRunden",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Topfregel",
                table: "TurnierRunden",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "TurnierTitelverteidiger",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TurnierInstanzId = table.Column<int>(type: "integer", nullable: false),
                    MannschaftId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TurnierTitelverteidiger", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TurnierTitelverteidiger_Mannschaften_MannschaftId",
                        column: x => x.MannschaftId,
                        principalTable: "Mannschaften",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TurnierTitelverteidiger_TurnierInstanzen_TurnierInstanzId",
                        column: x => x.TurnierInstanzId,
                        principalTable: "TurnierInstanzen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TurnierRunden_LaenderRanglisteId",
                table: "TurnierRunden",
                column: "LaenderRanglisteId");

            migrationBuilder.CreateIndex(
                name: "IX_TurnierTitelverteidiger_MannschaftId",
                table: "TurnierTitelverteidiger",
                column: "MannschaftId");

            migrationBuilder.CreateIndex(
                name: "IX_TurnierTitelverteidiger_TurnierInstanzId_MannschaftId",
                table: "TurnierTitelverteidiger",
                columns: new[] { "TurnierInstanzId", "MannschaftId" },
                unique: true);

            // #577: Bestand übernehmen, bevor die alten Spalten wegfallen. Der Haken wird zur Topfregel
            // „Titelverteidiger + Rangliste“ (1), der bisherige Titelverteidiger zum ersten Listeneintrag.
            migrationBuilder.Sql("""
                INSERT INTO "TurnierTitelverteidiger" ("TurnierInstanzId", "MannschaftId")
                SELECT "Id", "TitelverteidigerId" FROM "TurnierInstanzen" WHERE "TitelverteidigerId" IS NOT NULL;
                """);
            migrationBuilder.Sql("""
                UPDATE "TurnierRunden" SET "Topfregel" = 1 WHERE "TitelverteidigerInTopf1";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_TurnierInstanzen_Mannschaften_TitelverteidigerId",
                table: "TurnierInstanzen");

            migrationBuilder.DropIndex(
                name: "IX_TurnierInstanzen_TitelverteidigerId",
                table: "TurnierInstanzen");

            migrationBuilder.DropColumn(
                name: "TitelverteidigerInTopf1",
                table: "TurnierRunden");

            migrationBuilder.DropColumn(
                name: "TitelverteidigerId",
                table: "TurnierInstanzen");

            migrationBuilder.AddForeignKey(
                name: "FK_TurnierRunden_Ranglisten_LaenderRanglisteId",
                table: "TurnierRunden",
                column: "LaenderRanglisteId",
                principalTable: "Ranglisten",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Verlustbehaftet: Titelverteidiger-Liste, Topfregel, Länder-Rangliste und Anzahl werden nicht zurückgeführt.
            migrationBuilder.DropForeignKey(
                name: "FK_TurnierRunden_Ranglisten_LaenderRanglisteId",
                table: "TurnierRunden");

            migrationBuilder.DropTable(
                name: "TurnierTitelverteidiger");

            migrationBuilder.DropIndex(
                name: "IX_TurnierRunden_LaenderRanglisteId",
                table: "TurnierRunden");

            migrationBuilder.DropColumn(
                name: "LaenderRanglisteId",
                table: "TurnierRunden");

            migrationBuilder.DropColumn(
                name: "MeisterTopLaenderAnzahl",
                table: "TurnierRunden");

            migrationBuilder.DropColumn(
                name: "Topfregel",
                table: "TurnierRunden");

            migrationBuilder.AddColumn<bool>(
                name: "TitelverteidigerInTopf1",
                table: "TurnierRunden",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "TitelverteidigerId",
                table: "TurnierInstanzen",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TurnierInstanzen_TitelverteidigerId",
                table: "TurnierInstanzen",
                column: "TitelverteidigerId");

            migrationBuilder.AddForeignKey(
                name: "FK_TurnierInstanzen_Mannschaften_TitelverteidigerId",
                table: "TurnierInstanzen",
                column: "TitelverteidigerId",
                principalTable: "Mannschaften",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
