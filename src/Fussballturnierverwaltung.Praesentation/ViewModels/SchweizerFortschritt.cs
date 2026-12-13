using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Stand einer Schweizer Rundenfolge (#329), berechnet aus den Spielen der angezeigten Runde.</summary>
/// <param name="AktuellerSpieltag">Der höchste erzeugte Spieltag; 0 ohne Spiele.</param>
/// <param name="ZielSpieltage">Das Ziel der Runde oder, ohne eigenes, der Vorschlag nach Teilnehmerzahl.</param>
/// <param name="AktuellerSpieltagKomplett">Alle Spiele des höchsten Spieltags sind abgeschlossen.</param>
public readonly record struct SchweizerFortschritt(int AktuellerSpieltag, int ZielSpieltage, bool AktuellerSpieltagKomplett)
{
    public string FortschrittsText => $"Spieltag {AktuellerSpieltag} von {ZielSpieltage}";
    public string NaechsteRundeLabel => $"Spieltag {AktuellerSpieltag + 1} generieren";
    public bool NaechsteRundeMoeglich => AktuellerSpieltagKomplett && AktuellerSpieltag < ZielSpieltage;

    public static SchweizerFortschritt Aus(IEnumerable<SpielZeile> spiele, TurnierRunde? runde)
    {
        var alle = spiele.ToList();
        int aktueller = alle.Where(s => s.Spieltag.HasValue).Select(s => s.Spieltag!.Value).DefaultIfEmpty(0).Max();
        bool komplett = aktueller > 0 &&
            alle.Where(s => s.Spieltag == aktueller).All(s => s.Status == SpielStatus.Abgeschlossen);
        return new(aktueller, Ziel(runde), komplett);
    }

    private static int Ziel(TurnierRunde? runde) => runde is null
        ? 0
        : RundenKonfiguration.AusJson(runde.KonfigurationJson).AnzahlSpieltage
          ?? RundenKonfiguration.VorschlagAnzahlSpieltage(runde.EingangsMannschaftsanzahl);
}
