using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Application.Zugaenge;

namespace Fussballturnierverwaltung.Application.Validierung;

/// <summary>Was die Oberfläche von einer Ausnahme zeigen darf (#843 K10). Eine Positivliste: Ein unbekannter Typ
/// zeigt nie seinen Text, er kann Pfade, Abfragen oder Serveradressen nennen.</summary>
public static class Nutzermeldung
{
    public const string UNERWARTET = "Unerwarteter Fehler. Einzelheiten stehen im Log.";
    public const string DATEI_FEHLT = "Die Datei wurde nicht gefunden.";
    public const string DATEI =
        "Die Datei ließ sich nicht lesen oder schreiben. Ist sie noch in einem anderen Programm geöffnet?";

    /// <summary>Der für den Nutzer geschriebene Text; <c>null</c> bei einem technischen Fehler, der ins Log gehört.</summary>
    public static string? Aus(Exception ausnahme) => ausnahme switch
    {
        FachlicheException or ValidationException or KonfliktException => ausnahme.Message,
        KeinZugriffException or NichtAngemeldetException                => ausnahme.Message,
        DatenbankEinrichtungException or WebServerException             => ausnahme.Message,
        _                                                               => null
    };

    /// <summary>Der Text für die Oberfläche: die eigene Meldung, sonst ein allgemeiner Satz.</summary>
    public static string Anzeige(Exception ausnahme) => Aus(ausnahme) ?? Ersatz(ausnahme);

    // Eine fehlende oder gesperrte Datei (offen in Excel) kann der Nutzer selbst beheben, dafür braucht er den Hinweis.
    // Ihr Pfad bleibt weg, im Web ist es einer auf dem Host.
    private static string Ersatz(Exception ausnahme) => ausnahme switch
    {
        FileNotFoundException                      => DATEI_FEHLT,
        IOException or UnauthorizedAccessException => DATEI,
        _                                          => UNERWARTET
    };
}
