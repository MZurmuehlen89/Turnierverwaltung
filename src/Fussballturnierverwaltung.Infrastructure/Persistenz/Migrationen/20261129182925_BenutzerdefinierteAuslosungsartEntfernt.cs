using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fussballturnierverwaltung.Infrastructure.Persistenz.Migrationen
{
    /// <summary>#562: die Auslosungsart „Benutzerdefiniert“ (gespeichert als 5) ist entfallen – sie loste ohnehin zufällig.
    /// Bestehende Auslosungen und Vorgaben der Runden wechseln auf „Zufall“ (0); „Manuell“ behält den Wert 6. Kein Down:
    /// welche Zeilen vorher 5 waren, ist nicht mehr feststellbar.</summary>
    public partial class BenutzerdefinierteAuslosungsartEntfernt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE \"Auslosungen\" SET \"Auslosungsart\" = 0 WHERE \"Auslosungsart\" = 5;");
            migrationBuilder.Sql("UPDATE \"TurnierRunden\" SET \"VorgegebeneAuslosungsart\" = 0 WHERE \"VorgegebeneAuslosungsart\" = 5;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nichts zurückzunehmen (siehe Zusammenfassung oben).
        }
    }
}
