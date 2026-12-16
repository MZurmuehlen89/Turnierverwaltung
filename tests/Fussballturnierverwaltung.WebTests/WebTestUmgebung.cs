using System.Reflection;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Woher die Web-Tests Server und Datenbankserver nehmen (#796). Standard ist die gebaute <c>Web.dll</c> im
/// Quellbaum und das lokale PostgreSQL mit der Anmeldung aus <c>build/PostgreSQL-Einrichten.ps1</c> (Kennwort aus
/// pgpass.conf); beides lässt sich per Umgebungsvariable umlenken (GitHub Actions: Dienst-Container).</summary>
internal static class WebTestUmgebung
{
    public const string APP_VARIABLE = "TURNIERVERWALTUNG_WEBTEST_APP";
    public const string VERBINDUNG_VARIABLE = "TURNIERVERWALTUNG_WEBTEST_VERBINDUNG";

    /// <summary>Fester Zufalls-Seed des Servers (#519), wie bei den GUI-Tests.</summary>
    public const string ZUFALLS_SEED = "4711";

    /// <summary>Beim Bauen festgehalten (AssemblyMetadata im csproj).</summary>
    public static string RepoWurzel { get; } =
        typeof(WebTestUmgebung).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(a => a.Key == "RepoWurzel").Value!;

    /// <summary>Belege und Serverdaten dieses Laufs; der Workflow lädt den Ordner bei einem Fehler hoch.</summary>
    public static string ArtefaktOrdner => Path.Combine(RepoWurzel, "TestResults", "webtest");

    /// <summary>Verbindung ohne Datenbank; die Testdatenbank setzt <c>TestDatenbank</c> dazu.</summary>
    public static string Grundverbindung =>
        Environment.GetEnvironmentVariable(VERBINDUNG_VARIABLE) is { Length: > 0 } verbindung
            ? verbindung
            : "Host=localhost;Port=5432;Username=turnierverwaltung";

    /// <summary>Die gebaute Web-Anwendung im Quellbaum; der Testbau baut sie über den Projektverweis mit, in derselben
    /// Konfiguration.</summary>
    public static string WebDll()
    {
        if (Environment.GetEnvironmentVariable(APP_VARIABLE) is { Length: > 0 } pfad) return pfad;

        var konfiguration = new DirectoryInfo(AppContext.BaseDirectory).Parent!.Name;
        var dll = Path.Combine(RepoWurzel, "src", "Fussballturnierverwaltung.Web", "bin", konfiguration, "net10.0",
            "Fussballturnierverwaltung.Web.dll");
        return File.Exists(dll)
            ? dll
            : throw new FileNotFoundException($"Die Web-Anwendung ist nicht gebaut: {dll}");
    }
}
