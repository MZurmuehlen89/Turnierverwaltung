using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

namespace Fussballturnierverwaltung.Application.Spielplan;

/// <summary>Welche Entscheidungsspiele einer Runde entfallen, wenn die Ergebnisse der ignorierten Spiele gelöscht
/// werden (#484) — für die Rückfrage vor dem Löschen.</summary>
internal static class EntscheidungsspielVorschau
{
    public static IEnumerable<KaskadenEntscheidungsspielSchritt> Ermitteln(
        TurnierRunde runde, IReadOnlyList<Spiel> spiele, IReadOnlySet<int> ignoriert)
    {
        var geloescht = spiele.Where(s => s.Ergebnis is not null && ignoriert.Contains(s.Id)).ToList();
        if (geloescht.Count == 0) return [];

        return spiele
            .Where(s => s.IstEntscheidungsspiel)
            .GroupBy(s => (s.GruppenNummer, Platz: s.EntscheidetPlatz!.Value))
            .Where(paarung => paarung.Any(spiel => geloescht.Exists(g => Traegt(g, spiel))))
            .OrderBy(paarung => paarung.Key.Platz)
            .Select(paarung => new KaskadenEntscheidungsspielSchritt(
                runde.Id, runde.Name, paarung.Key.Platz, paarung.Key.GruppenNummer,
                [.. paarung.Select(s => s.Id)], paarung.Any(s => s.Ergebnis is not null)));
    }

    /// <summary>Ob <paramref name="spiel"/> ohne das Ergebnis von <paramref name="geloescht"/> keinen Anlass mehr hat:
    /// ein reguläres Spiel derselben Gruppe (die Tabelle ist nicht mehr vollständig) oder das Entscheidungsspiel einer
    /// höheren Grenze, aus dem eines seiner Teams kommt.</summary>
    private static bool Traegt(Spiel geloescht, Spiel spiel)
    {
        if (!geloescht.IstEntscheidungsspiel)
            return geloescht.GruppenNummer is null || geloescht.GruppenNummer == spiel.GruppenNummer;

        return geloescht.GruppenNummer == spiel.GruppenNummer && geloescht.EntscheidetPlatz < spiel.EntscheidetPlatz
            && new[] { geloescht.HeimMannschaftId, geloescht.AuswaertsMannschaftId }
                .Intersect([spiel.HeimMannschaftId, spiel.AuswaertsMannschaftId]).Any();
    }
}
