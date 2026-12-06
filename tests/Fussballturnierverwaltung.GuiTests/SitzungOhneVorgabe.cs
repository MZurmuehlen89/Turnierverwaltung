using System.Text.Json;
using GuiTest.Framework;
using Npgsql;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Startet die App ohne die Verbindungsvorgabe der übrigen GUI-Tests (#49, #750): Die Verbindung kommt aus
/// einer eigenen <c>einstellungen.json</c> im eigenen Datenpfad, die Felder der Datenbankwartung sind bearbeitbar. Das
/// Kennwort steht nicht darin: Wie bei einer Einrichtung per build/PostgreSQL-Einrichten.ps1 findet PostgreSQL es in
/// pgpass.conf (lokal und in CI).</summary>
internal static class SitzungOhneVorgabe
{
    private const string VORGABE_VARIABLE = "ConnectionStrings__Standard";
    private const string TESTDATENBANK_PRAEFIX = "turnierverwaltung_guitest_";

    // Nach „Verbinden“ legt die App die Testdatenbank an, falls der Test der erste des Laufs ist (Migration, Seed)
    public static readonly TimeSpan StartZeit = TimeSpan.FromMinutes(2);

    /// <summary>Verbindung zur Testdatenbank, wie sie die Einstellungsdatei bekommt, mit dem angegebenen Port.</summary>
    public static NpgsqlConnectionStringBuilder Ziel(TestDatenbank datenbank) =>
        new(GuiTestUmgebung.Grundverbindung) { Database = datenbank.Name };

    /// <summary>Schreibt die Einstellungsdatei in den Datenpfad und startet die App. Bricht vorher ab, wenn die
    /// Einstellungsdatei nicht sicher auf die Testdatenbank zeigt: Ohne Vorgabe entscheidet allein sie, mit welcher
    /// Datenbank die App arbeitet.</summary>
    public static AppSession Starten(TestDatenbank datenbank, string datenpfad, int port)
    {
        var ziel = Ziel(datenbank);
        if (!datenbank.Name.StartsWith(TESTDATENBANK_PRAEFIX, StringComparison.Ordinal))
            throw new InvalidOperationException($"'{datenbank.Name}' ist keine Testdatenbank, die App wird nicht gestartet.");
        if (Environment.GetEnvironmentVariable(VORGABE_VARIABLE) is { Length: > 0 })
            throw new InvalidOperationException($"{VORGABE_VARIABLE} ist gesetzt, die App hätte eine Vorgabe von außen.");
        if (ziel.Password is not null)
            throw new InvalidOperationException("Das Kennwort kommt aus pgpass.conf, eine Einstellungsdatei hätte es verschlüsselt.");

        Directory.CreateDirectory(datenpfad);
        File.WriteAllText(Path.Combine(datenpfad, "einstellungen.json"), JsonSerializer.Serialize(new
        {
            Datenbank = new { Server = ziel.Host, Port = port, Datenbank = ziel.Database, Benutzer = ziel.Username }
        }));

        return AppSession.Launch(new AppLaunchOptions(GuiTestUmgebung.AppPfad)
        {
            StartupTimeout = StartZeit,
            StartupFailureScreenshotPath = Path.Combine(datenbank.LaufOrdner, "fehlschlaege", $"app-start-{DateTime.Now:HHmmss-fff}.png"),
            Environment = new Dictionary<string, string>
            {
                ["TURNIERVERWALTUNG_DATENPFAD"] = datenpfad,
                ["Zufall__Seed"] = GuiTestUmgebung.ZUFALLS_SEED,
            },
        });
    }
}
