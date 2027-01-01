using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Spielplan;

/// <summary>
/// Schweizer System: generiert für jeden Spieltag eine neue Runde basierend auf der
/// aktuellen Tabelle. Vermeidet Rückspiele gegen bereits gespielte Gegner (Backtracking).
/// Bei ungerader Teamanzahl erhält das niedrigstplatzierte Team ohne vorheriges Freilos
/// (Rotation) ein Freilos. Farbausgleich: das Team mit weniger bisherigen Heimspielen bekommt
/// den Heimplatz. Die Paarungslogik selbst (Rang-Nachbar-Backtracking) ist eine bewusste
/// Vereinfachung gegenüber dem vollständigen FIDE-Dutch-System (explizite Punktgruppen,
/// Downfloater, Transpositionen) — siehe Issue #330.
/// </summary>
public class SchweizerSystemGenerator : ISpielplanGenerator
{
    // Wie in PaarungsSuche: Ohne Grenze sucht das Backtracking bei manchen Spielständen praktisch endlos (#862).
    private const int MAX_SUCHSCHRITTE = 200_000;

    public IReadOnlyList<Rundenart> UnterstützteRundenarten => [Rundenart.SchweizerSystem];

    public SpielplanErgebnis Generieren(SpielplanKontext kontext)
    {
        var teams = kontext.Mannschaften.ToList();
        int n = teams.Count;

        if (n < 2) throw new FachlicheException(
            $"Schweizer System benötigt mindestens 2 Mannschaften (waren: {n}).");

        // Normalize forbidden pairs: (min(a,b), max(a,b)) for order-independent lookup
        var verboten = kontext.BereitsGespielt is null
            ? new HashSet<(int, int)>()
            : kontext.BereitsGespielt
                .Select(p => (Math.Min(p.TeamAId, p.TeamBId), Math.Max(p.TeamAId, p.TeamBId)))
                .ToHashSet();

        // Odd number of teams: niedrigstplatziertes Team ohne vorheriges Freilos sitzt aus
        // (Rotation) — Fallback auf absolut letztes Team, falls alle verbleibenden Kandidaten
        // schon einmal ausgesetzt haben.
        if (n % 2 == 1)
        {
            var freilosHistorie = kontext.FreilosHistorie ?? (IReadOnlySet<int>)new HashSet<int>();
            var freilosTeam = teams.AsEnumerable().Reverse().FirstOrDefault(t => !freilosHistorie.Contains(t.Id))
                            ?? teams[^1];
            teams = teams.Where(t => t.Id != freilosTeam.Id).ToList();
        }

        var paarungen = Paaren(teams, verboten);

        var heimBilanz = kontext.HeimBilanz ?? new Dictionary<int, int>();

        int spieltag = kontext.Spieltag ?? 1;
        int spielNr  = kontext.StartSpielNummer;
        var spiele   = new List<Spiel>();

        foreach (var (a, b) in paarungen)
        {
            // Farbausgleich: das Team mit weniger bisherigen Heimspielen bekommt den Heimplatz;
            // bei Gleichstand bleibt das ranghöhere Team (a) Heim.
            var (heim, auswaerts) = heimBilanz.GetValueOrDefault(a.Id) <= heimBilanz.GetValueOrDefault(b.Id)
                ? (a, b) : (b, a);

            spiele.Add(new Spiel
            {
                TurnierInstanzId      = kontext.Runde.TurnierInstanzId,
                TurnierRundeId        = kontext.Runde.Id,
                Spielnummer           = spielNr++,
                Spieltag              = spieltag,
                HeimMannschaftId      = heim.Id,
                AuswaertsMannschaftId = auswaerts.Id,
                Status                = SpielStatus.Geplant,
            });
        }

        return new SpielplanErgebnis { Runde = kontext.Runde, Spiele = spiele };
    }

    /// <summary>Paarungen ohne Wiederholung nach Rangnachbarn; erreicht diese Suche die Grenze, sucht
    /// <see cref="PaarungsSuche"/> weiter. Gibt es keine, wird mit Wiederholungen gepaart.</summary>
    private static List<(Mannschaft, Mannschaft)> Paaren(List<Mannschaft> teams, HashSet<(int, int)> verboten)
    {
        int schritte = 0;
        if (HatUngeradesLager(teams, verboten)) return SchweizerPaaren(teams, [], ref schritte)!;

        var paarungen = SchweizerPaaren(teams, verboten, ref schritte);
        if (paarungen is null && schritte > MAX_SUCHSCHRITTE) paarungen = OhneRangnachbarnPaaren(teams, verboten);

        // Ohne Verbote geht jeder erste Versuch auf – die Grenze wird hier nie erreicht.
        int ohneVerbote = 0;
        return paarungen ?? SchweizerPaaren(teams, [], ref ohneVerbote)!;
    }

    /// <summary>Zerfallen die Teams in Lager, deren Mitglieder nur noch untereinander spielen dürfen, und ist eines
    /// ungerade, gibt es keine Paarung ohne Wiederholung. Das vorab zu erkennen erspart die Suche bis zur Grenze.</summary>
    private static bool HatUngeradesLager(List<Mannschaft> teams, HashSet<(int, int)> verboten)
    {
        var offen = teams.ToList();
        while (offen.Count > 0)
        {
            var lager = new List<Mannschaft> { offen[^1] };
            offen.RemoveAt(offen.Count - 1);
            for (int i = 0; i < lager.Count; i++)
            {
                var mitglied = lager[i];
                lager.AddRange(offen.Where(t => !verboten.Contains(Schluessel(mitglied, t))));
                offen.RemoveAll(t => !verboten.Contains(Schluessel(mitglied, t)));
            }
            if (lager.Count % 2 != 0) return true;
        }
        return false;
    }

    private static List<(Mannschaft, Mannschaft)>? OhneRangnachbarnPaaren(
        List<Mannschaft> teams, HashSet<(int, int)> verboten)
    {
        var ergebnis = PaarungsSuche.Finden(
            [.. Enumerable.Range(0, teams.Count)],
            (a, b) => !verboten.Contains(Schluessel(teams[a], teams[b])),
            freilose: 0, darfFreilos: _ => false);

        // Ranghöheres Team zuerst, Paare nach Rang – wie bei der Suche nach Rangnachbarn.
        return ergebnis.Loesbar == true
            ? [.. ergebnis.Paare
                .Select(p => (Oben: Math.Min(p.Team, p.Gegner), Unten: Math.Max(p.Team, p.Gegner)))
                .OrderBy(p => p.Oben)
                .Select(p => (teams[p.Oben], teams[p.Unten]))]
            : null;
    }

    private static (int, int) Schluessel(Mannschaft a, Mannschaft b) => (Math.Min(a.Id, b.Id), Math.Max(a.Id, b.Id));

    /// <summary>
    /// Rekursives Backtracking: paart teams[0] mit dem erstbesten Partner ohne Rematch,
    /// löst das Restproblem rekursiv. Gibt null zurück, wenn keine zulässige Paarung existiert oder
    /// <paramref name="schritte"/> die Grenze überschreitet.
    /// </summary>
    private static List<(Mannschaft, Mannschaft)>? SchweizerPaaren(
        List<Mannschaft> teams,
        HashSet<(int, int)> verboten,
        ref int schritte)
    {
        if (teams.Count == 0) return [];
        if (++schritte > MAX_SUCHSCHRITTE) return null;

        var erster     = teams[0];
        var kandidaten = teams.Skip(1).ToList();

        for (int j = 0; j < kandidaten.Count && schritte <= MAX_SUCHSCHRITTE; j++)
        {
            var zweiter = kandidaten[j];

            if (verboten.Contains(Schluessel(erster, zweiter))) continue;

            var restTeams     = kandidaten.Where((_, i) => i != j).ToList();
            var restPaarungen = SchweizerPaaren(restTeams, verboten, ref schritte);

            if (restPaarungen is not null)
            {
                var result = new List<(Mannschaft, Mannschaft)> { (erster, zweiter) };
                result.AddRange(restPaarungen);
                return result;
            }
        }

        return null;
    }
}
