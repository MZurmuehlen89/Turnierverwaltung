using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class KategorieKlubwettbewerb : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // #551: Europapokal und Klub-WM bekommen die Kategorie „Klubwettbewerb“ (6). Vorher Vereinspokal (2) bzw.
            // Weltmeisterschaft (0); selbst geänderte Kategorien bleiben.
            migrationBuilder.Sql("""
                UPDATE "TurnierInstanzen" SET "Kategorie" = 6
                WHERE ("Kategorie" = 2 AND ("Name" LIKE 'UEFA Champions League%' OR "Name" LIKE 'UEFA Europa League%'
                        OR "Name" LIKE 'UEFA Conference League%'))
                   OR ("Kategorie" = 0 AND "Name" LIKE 'FIFA Klub-WM%');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Die alte Anwendung kennt die 6 nicht: Klub-WM zurück zu Weltmeisterschaft, alles Übrige zu Vereinspokal.
            migrationBuilder.Sql("""
                UPDATE "TurnierInstanzen" SET "Kategorie" = CASE WHEN "Name" LIKE 'FIFA Klub-WM%' THEN 0 ELSE 2 END
                WHERE "Kategorie" = 6;
                """);
        }
    }
}
