using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.Connections;
using Npgsql;
using System.Net.Sockets;

namespace Fussballturnierverwaltung.Web.Betrieb;

/// <summary>Startpfad des Web-Servers (#795): Verbindung nur aus der Konfiguration, Datenbank vorbereiten, bei einem
/// Fehler eine verständliche Meldung im Log und auf der Konsole und ein Exit-Code ungleich 0. Ein Verbindungsformular
/// wie in WinUI (#49) gibt es nicht, und ein Rückfall auf <c>einstellungen.json</c> bliebe für den Betrieb unsichtbar.</summary>
public static class WebStart
{
    public const int ERFOLG = 0;
    public const int FEHLER = 1;

    /// <summary>Startbefehl: gibt nur einen Einmal-Link aus und endet.</summary>
    public const string ADMINISTRATOR_LINK = "--administrator-link";

    /// <returns>Die Meldung, wenn keine Verbindung konfiguriert ist, sonst <c>null</c>.</returns>
    public static string? VerbindungFehlt(IConfiguration konfiguration) =>
        string.IsNullOrWhiteSpace(konfiguration.GetConnectionString("Standard"))
            ? "Es ist keine Datenbankverbindung eingetragen. Bitte „ConnectionStrings:Standard“ in der appsettings.json "
              + "neben dem Programm oder in der Umgebungsvariable ConnectionStrings__Standard setzen, zum Beispiel "
              + "„Host=localhost;Database=turnierverwaltung;Username=turnierverwaltung“. Das Kennwort gehört nicht dorthin, "
              + "sondern in die Kennwortdatei von PostgreSQL (pgpass.conf unter %APPDATA%\\postgresql, oder über PGPASSFILE)."
            : null;

    /// <summary>Die Ursache zu einer Ausnahme beim Vorbereiten der Datenbank – ohne Kennwort.</summary>
    public static string Ursache(Exception fehler, string zeichenfolge)
    {
        NpgsqlConnectionStringBuilder ziel;
        try
        {
            ziel = new NpgsqlConnectionStringBuilder(zeichenfolge);
        }
        catch (ArgumentException)
        {
            // Nicht die Zeichenfolge nennen: Sie kann ein Kennwort enthalten.
            return "Die Verbindungszeichenfolge in ConnectionStrings:Standard ist ungültig. Erwartet wird zum Beispiel "
                + "„Host=localhost;Database=turnierverwaltung;Username=turnierverwaltung“.";
        }
        var meldung = Verbindungspruefung.VerbindungsfehlerFinden(fehler) is { } verbindungsfehler
            ? Verbindungspruefung.Ursache(verbindungsfehler, ziel)
            : fehler.GetBaseException().Message;
        return $"Die Datenbank „{ziel.Database}“ auf {ziel.Host}:{ziel.Port} konnte nicht vorbereitet werden: {meldung}";
    }

    /// <summary>Verhindert den Start mit einer Adresse, die mehr als erlaubt erreicht (<see cref="LokalerZugriff"/>), und
    /// mit einer Freigabe, die nicht stimmt (<see cref="Netzbetrieb"/>).</summary>
    public static int AdressenPruefen(WebApplication app, string? netzfehler = null) =>
        (netzfehler ?? LokalerZugriff.AdressFehler(app.Configuration, app.Services.GetService<Netzzugang>())) is { } fehler
            ? Melden(app, fehler, null)
            : ERFOLG;

    /// <summary>Prüft die Konfiguration und bereitet die Datenbank vor (Migration und Seed unter der Sperre).</summary>
    /// <returns><see cref="ERFOLG"/> oder <see cref="FEHLER"/>.</returns>
    public static async Task<int> DatenbankVorbereitenAsync(WebApplication app)
    {
        if (VerbindungFehlt(app.Configuration) is { } fehlt) return Melden(app, fehlt, null);

        try
        {
            await using var scope = app.Services.ServerScopeAnlegen();
            using var vorgang = app.Logger.Vorgang("Datenbank prüfen und ergänzen");
            await scope.ServiceProvider.GetRequiredService<DatenbankWartungService>().PruefenUndErgaenzenAsync();
            return ERFOLG;
        }
        catch (Exception ex)
        {
            return Melden(app, Ursache(ex, app.Configuration.GetConnectionString("Standard")!), ex);
        }
    }

    /// <summary>Schreibt einen Einmal-Link für den schon laufenden Server auf die Konsole (#658), für Rechner ohne die
    /// WinUI-App. Nötig sind dieselbe Adresse und derselbe Datenordner wie beim Server; ins Log kommt der Link nicht.</summary>
    public static int AdministratorLinkAusgeben(WebApplication app)
    {
        var adresse = LokalerZugriff.KonfigurierteAdressen(app.Configuration).FirstOrDefault() ?? "http://localhost:5000";
        Console.WriteLine(app.Services.GetRequiredService<AdministratorLink>().Ausstellen(new Uri(adresse)));
        return ERFOLG;
    }

    /// <summary>Läuft, bis der Server beendet wird. Ein belegter Port (#52) endet mit einer Meldung statt mit einem
    /// Stacktrace.</summary>
    /// <returns><see cref="ERFOLG"/> oder <see cref="FEHLER"/>.</returns>
    public static async Task<int> AusfuehrenAsync(WebApplication app)
    {
        await using var anwendung = app;
        try
        {
            await app.StartAsync();
        }
        catch (IOException ex) when (ex.InnerException is AddressInUseException)
        {
            return Melden(app, $"Der Web-Server startet nicht: Die Adresse {app.Configuration["urls"]} ist belegt, "
                + "dort lauscht schon ein anderes Programm.", ex);
        }
        catch (SocketException ex)
        {
            return Melden(app, $"Der Web-Server startet nicht: Unter {app.Configuration["urls"]} kann er nicht lauschen. "
                + "Die Adresse gehört diesem PC nicht (mehr), oder Windows gibt den Port nicht frei.", ex);
        }
        await app.WaitForShutdownAsync();
        return ERFOLG;
    }

    // Auf die Konsole zusätzlich: Das Log liegt in einer Datei, wer die exe per Doppelklick startet, sieht sonst nichts.
    private static int Melden(WebApplication app, string meldung, Exception? ausnahme)
    {
        app.Logger.LogCritical(ausnahme, "Der Web-Server startet nicht. {Meldung}", meldung);
        Console.Error.WriteLine(meldung);
        return FEHLER;
    }
}
