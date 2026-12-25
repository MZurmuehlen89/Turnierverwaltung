using Fussballturnierverwaltung.Infrastructure.Wartung;
using Microsoft.Extensions.Configuration;

namespace Fussballturnierverwaltung.Infrastructure.Datenbankserver;

/// <summary>Findet die Programme des eigenen Datenbankservers (#52): <c>pgsql\bin</c> neben der App (so liefert sie
/// der Installer), sonst der Ordner aus der Konfiguration (Entwicklung, Tests, CI).</summary>
public class DatenbankserverProgramme(IConfiguration konfiguration, string anwendungsordner)
{
    public const string SCHLUESSEL = "Datenbankserver:Programmordner";

    /// <returns>Den <c>bin</c>-Ordner, oder <c>null</c>, wenn keiner <c>pg_ctl</c> enthält. Je Aufruf neu gesucht.</returns>
    public string? Ordner() => Finden(Path.Combine(anwendungsordner, "pgsql", "bin"), konfiguration[SCHLUESSEL]);

    public static string? Finden(string nebenDerApp, string? ausKonfiguration) =>
        new[] { nebenDerApp, ausKonfiguration }.FirstOrDefault(ordner =>
            !string.IsNullOrWhiteSpace(ordner) && new PostgresWerkzeuge([ordner]).Finden("pg_ctl") is not null);
}
