using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Migrationen
{
    /// <summary>#847: Aus jedem Helfer-Zugang (#658) wird ein Benutzer, der in dessen Turnier zuschaut. Von Hand geschrieben:
    /// Die Tabelle wird umbenannt statt neu angelegt, denn Cookies verweisen auf die Id, und QR-Code und PIN sollen weiter
    /// gelten. Die Identity der Tabelle zählt dabei weiter, alte Ids kommen nicht wieder.</summary>
    public partial class Benutzerkonten : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_TurnierZugaenge_TurnierInstanzen_TurnierInstanzId", table: "TurnierZugaenge");
            migrationBuilder.DropIndex(name: "IX_TurnierZugaenge_TurnierInstanzId", table: "TurnierZugaenge");
            migrationBuilder.DropPrimaryKey(name: "PK_TurnierZugaenge", table: "TurnierZugaenge");

            migrationBuilder.RenameTable(name: "TurnierZugaenge", newName: "Benutzerkonten");
            migrationBuilder.RenameColumn(name: "Bezeichnung", table: "Benutzerkonten", newName: "Name");
            migrationBuilder.RenameColumn(name: "Gesperrt", table: "Benutzerkonten", newName: "Deaktiviert");
            migrationBuilder.AddPrimaryKey(name: "PK_Benutzerkonten", table: "Benutzerkonten", column: "Id");

            migrationBuilder.AlterColumn<string>(name: "SchluesselGeschuetzt", table: "Benutzerkonten", type: "text",
                nullable: true, collation: "deutsch", oldClrType: typeof(string), oldType: "text", oldCollation: "deutsch");
            migrationBuilder.AlterColumn<string>(name: "PinGeschuetzt", table: "Benutzerkonten", type: "text",
                nullable: true, collation: "deutsch", oldClrType: typeof(string), oldType: "text", oldCollation: "deutsch");
            migrationBuilder.AlterColumn<DateTime>(name: "GueltigBis", table: "Benutzerkonten", type: "timestamp with time zone",
                nullable: true, oldClrType: typeof(DateTime), oldType: "timestamp with time zone");

            migrationBuilder.AddColumn<bool>(name: "IstAppAdministrator", table: "Benutzerkonten", type: "boolean",
                nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<bool>(name: "Anonymisiert", table: "Benutzerkonten", type: "boolean",
                nullable: false, defaultValue: false);
            migrationBuilder.AddColumn<DateTime>(name: "LetzteAnmeldung", table: "Benutzerkonten", type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Turnierzuordnungen",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BenutzerkontoId = table.Column<int>(type: "integer", nullable: false),
                    TurnierInstanzId = table.Column<int>(type: "integer", nullable: false),
                    Gruppe = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Turnierzuordnungen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Turnierzuordnungen_Benutzerkonten_BenutzerkontoId",
                        column: x => x.BenutzerkontoId,
                        principalTable: "Benutzerkonten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Turnierzuordnungen_TurnierInstanzen_TurnierInstanzId",
                        column: x => x.TurnierInstanzId,
                        principalTable: "TurnierInstanzen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Gruppe 0 = Zuschauer: Bisher durfte jeder Zugang nur lesen
            migrationBuilder.Sql("""
                INSERT INTO "Turnierzuordnungen" ("BenutzerkontoId", "TurnierInstanzId", "Gruppe")
                SELECT "Id", "TurnierInstanzId", 0 FROM "Benutzerkonten" ORDER BY "Id";
                """);
            // Ob sich jemand früher einmal angemeldet hat, ist nicht aufgezeichnet; bekannt sind nur die jetzt Angemeldeten
            migrationBuilder.Sql("""
                UPDATE "Benutzerkonten" SET "LetzteAnmeldung" = now() WHERE "GeraeteKennung" IS NOT NULL;
                """);
            migrationBuilder.DropColumn(name: "TurnierInstanzId", table: "Benutzerkonten");

            migrationBuilder.CreateIndex(
                name: "IX_Turnierzuordnungen_BenutzerkontoId_TurnierInstanzId",
                table: "Turnierzuordnungen",
                columns: new[] { "BenutzerkontoId", "TurnierInstanzId" },
                unique: true);
            migrationBuilder.CreateIndex(
                name: "IX_Turnierzuordnungen_TurnierInstanzId",
                table: "Turnierzuordnungen",
                column: "TurnierInstanzId");
        }

        /// <summary>Verlustbehaftet: Ein Zugang gehört zu genau einem Turnier. Benutzer ohne Turnier und anonymisierte
        /// entfallen, von mehreren Turnieren bleibt das älteste, und wer unbefristet war, ist abgelaufen.</summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(name: "TurnierInstanzId", table: "Benutzerkonten", type: "integer", nullable: true);
            migrationBuilder.Sql("""
                UPDATE "Benutzerkonten" k SET "TurnierInstanzId" =
                    (SELECT min(z."TurnierInstanzId") FROM "Turnierzuordnungen" z WHERE z."BenutzerkontoId" = k."Id");
                DELETE FROM "Benutzerkonten" WHERE "TurnierInstanzId" IS NULL OR "Anonymisiert";
                UPDATE "Benutzerkonten" SET "GueltigBis" = now() WHERE "GueltigBis" IS NULL;
                """);
            migrationBuilder.DropTable(name: "Turnierzuordnungen");

            migrationBuilder.DropColumn(name: "LetzteAnmeldung", table: "Benutzerkonten");
            migrationBuilder.DropColumn(name: "Anonymisiert", table: "Benutzerkonten");
            migrationBuilder.DropColumn(name: "IstAppAdministrator", table: "Benutzerkonten");
            migrationBuilder.AlterColumn<int>(name: "TurnierInstanzId", table: "Benutzerkonten", type: "integer",
                nullable: false, oldClrType: typeof(int), oldType: "integer", oldNullable: true);
            migrationBuilder.AlterColumn<DateTime>(name: "GueltigBis", table: "Benutzerkonten", type: "timestamp with time zone",
                nullable: false, oldClrType: typeof(DateTime), oldType: "timestamp with time zone", oldNullable: true);
            migrationBuilder.AlterColumn<string>(name: "PinGeschuetzt", table: "Benutzerkonten", type: "text",
                nullable: false, collation: "deutsch", oldClrType: typeof(string), oldType: "text", oldNullable: true, oldCollation: "deutsch");
            migrationBuilder.AlterColumn<string>(name: "SchluesselGeschuetzt", table: "Benutzerkonten", type: "text",
                nullable: false, collation: "deutsch", oldClrType: typeof(string), oldType: "text", oldNullable: true, oldCollation: "deutsch");

            migrationBuilder.DropPrimaryKey(name: "PK_Benutzerkonten", table: "Benutzerkonten");
            migrationBuilder.RenameColumn(name: "Deaktiviert", table: "Benutzerkonten", newName: "Gesperrt");
            migrationBuilder.RenameColumn(name: "Name", table: "Benutzerkonten", newName: "Bezeichnung");
            migrationBuilder.RenameTable(name: "Benutzerkonten", newName: "TurnierZugaenge");
            migrationBuilder.AddPrimaryKey(name: "PK_TurnierZugaenge", table: "TurnierZugaenge", column: "Id");
            migrationBuilder.CreateIndex(name: "IX_TurnierZugaenge_TurnierInstanzId", table: "TurnierZugaenge", column: "TurnierInstanzId");
            migrationBuilder.AddForeignKey(name: "FK_TurnierZugaenge_TurnierInstanzen_TurnierInstanzId", table: "TurnierZugaenge",
                column: "TurnierInstanzId", principalTable: "TurnierInstanzen", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
        }
    }
}
