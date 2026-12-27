using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Warum ein Zugang nicht (mehr) gilt.</summary>
public enum ZugangsFehler
{
    /// <summary>Nie vergeben, gelöscht oder durch einen neuen Code ersetzt: Das lässt sich nicht unterscheiden.</summary>
    Unbekannt,
    Deaktiviert,
    Abgelaufen,
    AnderesGeraet
}

public static class ZugangsPruefung
{
    /// <summary>Deaktiviert oder abgelaufen (ohne Frist nie); das Gerät prüft der Aufrufer, weil es beim Anmelden noch keines gibt.</summary>
    public static ZugangsFehler? Fehler(Benutzerkonto? konto, DateTime jetztUtc) => konto switch
    {
        null => ZugangsFehler.Unbekannt,
        { Deaktiviert: true } => ZugangsFehler.Deaktiviert,
        _ when IstAbgelaufen(konto, jetztUtc) => ZugangsFehler.Abgelaufen,
        _ => null
    };

    public static bool IstAbgelaufen(Benutzerkonto konto, DateTime jetztUtc) => konto.GueltigBis <= jetztUtc;

    public static string Meldung(this ZugangsFehler fehler) => fehler switch
    {
        ZugangsFehler.Deaktiviert => "Dieser Zugang ist deaktiviert. Bitte wende dich an die Turnierleitung.",
        ZugangsFehler.Abgelaufen => "Dieser Zugang ist abgelaufen. Bitte wende dich an die Turnierleitung.",
        ZugangsFehler.AnderesGeraet =>
            "Dieser Zugang ist schon auf einem anderen Gerät angemeldet. Die Turnierleitung kann dir einen neuen Code geben.",
        _ => "Dieser Code gilt nicht oder nicht mehr. Bitte lass dir von der Turnierleitung den aktuellen zeigen."
    };
}
