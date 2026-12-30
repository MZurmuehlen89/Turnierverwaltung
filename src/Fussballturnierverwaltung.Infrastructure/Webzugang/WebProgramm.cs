using Microsoft.Extensions.Configuration;

namespace Fussballturnierverwaltung.Infrastructure.Webzugang;

/// <summary>Wo das Web-Programm liegt: aus der Konfiguration (Entwicklung, Tests), sonst
/// <c>web\Fussballturnierverwaltung.Web.exe</c> (so liefert es der Installer).</summary>
public static class WebProgramm
{
    public const string SCHLUESSEL = "Web:Programm";
    public const string NAME = "Fussballturnierverwaltung.Web.exe";

    /// <returns><c>null</c>, wenn es fehlt.</returns>
    public static string? Finden(IConfiguration konfiguration, string anwendungsordner) =>
        // Die Einstellung zuerst: Eine alte Handkopie unter web\ darf den frisch gebauten Stand nicht verdecken (#845)
        new[] { konfiguration[SCHLUESSEL], Ausgeliefert(anwendungsordner) }.FirstOrDefault(File.Exists);

    public static string Ausgeliefert(string anwendungsordner) => Path.Combine(anwendungsordner, "web", NAME);
}
