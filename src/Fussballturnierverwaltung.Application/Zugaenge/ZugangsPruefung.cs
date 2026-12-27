using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Warum ein Zugang nicht (mehr) gilt.</summary>
public enum ZugangsFehler
{
    /// <summary>Nie vergeben, gelöscht oder durch einen neuen Code ersetzt: Das lässt sich nicht unterscheiden.</summary>
    Unbekannt,
    Gesperrt,
    Abgelaufen,
    AnderesGeraet
}

public static class ZugangsPruefung
{
    /// <summary>Sperre und Frist; das Gerät prüft der Aufrufer, weil es beim Anmelden noch keines gibt.</summary>
    public static ZugangsFehler? Fehler(TurnierZugang? zugang, DateTime jetztUtc) => zugang switch
    {
        null => ZugangsFehler.Unbekannt,
        { Gesperrt: true } => ZugangsFehler.Gesperrt,
        _ when IstAbgelaufen(zugang, jetztUtc) => ZugangsFehler.Abgelaufen,
        _ => null
    };

    public static bool IstAbgelaufen(TurnierZugang zugang, DateTime jetztUtc) => zugang.GueltigBis <= jetztUtc;

    public static string Meldung(this ZugangsFehler fehler) => fehler switch
    {
        ZugangsFehler.Gesperrt => "Dieser Zugang ist gesperrt. Bitte wende dich an die Turnierleitung.",
        ZugangsFehler.Abgelaufen => "Dieser Zugang ist abgelaufen. Bitte wende dich an die Turnierleitung.",
        ZugangsFehler.AnderesGeraet =>
            "Dieser Zugang ist schon auf einem anderen Gerät angemeldet. Die Turnierleitung kann dir einen neuen Code geben.",
        _ => "Dieser Code gilt nicht oder nicht mehr. Bitte lass dir von der Turnierleitung den aktuellen zeigen."
    };
}
