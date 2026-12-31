namespace Fussballturnierverwaltung.Application.Konflikte;

/// <summary>Nicht gespeichert, weil jemand anderes denselben Datensatz inzwischen geändert hat (#656). Wer ihn mit Namen und
/// Uhrzeit zeigen kann, nimmt <see cref="Konflikt"/>; die Meldung hier genügt überall sonst.</summary>
public sealed class KonfliktAusnahme(Konflikt konflikt, Exception? ursache = null) : Exception(Text(konflikt), ursache)
{
    public Konflikt Konflikt { get; } = konflikt;

    private static string Text(Konflikt konflikt)
    {
        var was = konflikt.Gegenstand switch
        {
            Konfliktgegenstand.Spiel     => konflikt.Geloescht ? "Das Spiel" : "Die Paarung",
            Konfliktgegenstand.Ergebnis  => "Das Ergebnis",
            Konfliktgegenstand.Auslosung => "Die Auslosung",
            _                            => "Das Turnier"
        };
        return $"{was} wurde inzwischen an anderer Stelle {(konflikt.Geloescht ? "gelöscht" : "geändert")}. Bitte neu laden.";
    }
}
