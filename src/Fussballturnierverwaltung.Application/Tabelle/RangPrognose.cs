using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Tabelle;

/// <summary>Sagt voraus, was aus dem Tabellenstand noch werden kann: bester und schlechtester Rang je Team und
/// daraus, ob Rang oder Weiterkommen schon feststehen. Ohne Datenbankzugriff, die Tabellen selbst rechnet
/// <see cref="TabellenRechner"/> (#439).</summary>
public static class RangPrognose
{
    // ── Liga: Schranken über die Punkte ───────────────────────────────────

    /// <summary>Setzt <see cref="TabellenEintrag.BesterRang"/>/<see cref="TabellenEintrag.SchlechtesterRang"/>
    /// einer Liga-Tabelle (Issue #343, Liga-Gegenstück zu #202). Anders als in der Gruppe
    /// (<see cref="GruppenRaengeSetzen"/>) wird nicht jede Ergebniskombination der offenen Spiele durchgerechnet
    /// (6^n ist bei z. B. 18 offenen Spielen je Ligaphasen-Spieltag nicht berechenbar), sondern konservativ über
    /// Punkte-Schranken: bester Rang = 1 + Anzahl Teams, die selbst im schlechtesten Fall mehr Punkte haben als
    /// das Team im besten Fall; schlechtester Rang = 1 + Anzahl Teams, die im besten Fall mindestens so viele
    /// Punkte erreichen können wie das Team im schlechtesten Fall (Punktgleichheit zählt als "kann vorbeiziehen",
    /// da Tiebreaker bei offenen Spielen nicht vorhersagbar sind). Kann einen tatsächlich schon feststehenden
    /// Rang übersehen, meldet aber nie fälschlich einen zu engen Bereich.
    /// Bleibt aus, solange der Rest der Runde unbekannt ist (noch unaufgelöste Platzhalter-Spiele, Schweizer
    /// System ohne Spieltag-Anzahl).</summary>
    public static void LigaRaengeSetzen(
        IReadOnlyList<TabellenEintrag> tabelle, TurnierRunde runde, IReadOnlyList<Spiel> alleSpiele, PunkteRegel punkteRegel,
        IReadOnlyList<Platzgrenze>? grenzen = null)
    {
        var verbleibend = VerbleibendeSpieleProTeam(runde, EntscheidungsspielTrennung.Regulaer(alleSpiele), tabelle);
        if (verbleibend is null) return;

        if (verbleibend.Values.All(n => n == 0))
        {
            // alles gespielt - jeder Rang ist final, außer an einem ausstehenden Entscheidungsspiel (#484)
            EndgueltigeRaengeSetzen(tabelle, grenzen ?? [], EntscheidungsspielTrennung.Paarungen(alleSpiele));
            return;
        }

        // Punktgleichheit zählt hier ohnehin als „kann vorbeiziehen“ und schließt beide Plätze jeder Grenze ein.
        PunkteSchrankenAnwenden(tabelle, verbleibend, punkteRegel);
    }

    private static void EndgueltigeRaengeSetzen(
        IReadOnlyList<TabellenEintrag> tabelle, IReadOnlyList<Platzgrenze> grenzen,
        IReadOnlyList<EntscheidungsspielPaarung> angesetzt)
    {
        foreach (var e in tabelle)
        {
            (e.BesterRang, e.SchlechtesterRang) = EntscheidungsspielBedarf.Rangbereich(tabelle, grenzen, angesetzt, e.Rang);
            e.PlatzOffen = e.BesterRang != e.SchlechtesterRang;
        }
    }

    /// <summary>Ob alle regulären Spiele einer Runde oder Gruppe ein Ergebnis haben – auch alle Spieltage eines
    /// Schweizer Systems (#484). Ohne ein Spiel ist nichts ausgespielt.</summary>
    internal static bool AllesGespielt(TurnierRunde runde, IReadOnlyList<Spiel> regulaere)
    {
        if (regulaere.Count == 0 || regulaere.Any(s => s.HeimMannschaftId is null || s.AuswaertsMannschaftId is null
                                                      || !TabellenRechner.HatErgebnis(s)))
            return false;

        return runde.Rundenart != Rundenart.SchweizerSystem
            || (RundenKonfiguration.AusJson(runde.KonfigurationJson).AnzahlSpieltage is { } anzahl
                && regulaere.Max(s => s.Spieltag ?? 0) >= anzahl);
    }

    /// <summary>Markiert die Einträge, deren Rang nach <see cref="LigaRaengeSetzen"/> feststeht: bester und
    /// schlechtester Rang sind gleich dem aktuellen.</summary>
    public static void SicherPositionierteMarkieren(IReadOnlyList<TabellenEintrag> tabelle)
    {
        foreach (var eintrag in tabelle)
            eintrag.SicherPositioniert = eintrag.BesterRang == eintrag.Rang && eintrag.SchlechtesterRang == eintrag.Rang;
    }

    private static void PunkteSchrankenAnwenden(
        IReadOnlyList<TabellenEintrag> tabelle, Dictionary<int, int> verbleibend, PunkteRegel punkteRegel)
    {
        var (minProSpiel, maxProSpiel) = PunkteSpanneJeSpiel(punkteRegel);
        var schranken = tabelle.ToDictionary(
            e => e.Mannschaft.Id,
            e => (Min: e.Punkte + verbleibend[e.Mannschaft.Id] * minProSpiel,
                  Max: e.Punkte + verbleibend[e.Mannschaft.Id] * maxProSpiel));

        foreach (var eintrag in tabelle)
        {
            var (eigenMin, eigenMax) = schranken[eintrag.Mannschaft.Id];
            var andere = schranken.Where(kv => kv.Key != eintrag.Mannschaft.Id).Select(kv => kv.Value).ToList();
            eintrag.BesterRang        = 1 + andere.Count(s => s.Min > eigenMax);
            eintrag.SchlechtesterRang = 1 + andere.Count(s => s.Max >= eigenMin);
        }
    }

    private static (int Min, int Max) PunkteSpanneJeSpiel(PunkteRegel regel) =>
        (Math.Min(regel.PunkteFuerSieg, Math.Min(regel.PunkteFuerUnentschieden, regel.PunkteFuerNiederlage)),
         Math.Max(regel.PunkteFuerSieg, Math.Max(regel.PunkteFuerUnentschieden, regel.PunkteFuerNiederlage)));

    /// <summary>Anzahl noch ausstehender Spiele je Team, oder <c>null</c> wenn diese nicht zuverlässig bestimmbar
    /// ist. Schweizer System: künftige Spieltage sind noch nicht generiert, daher kommen zu den angesetzten offenen
    /// Spielen (<see cref="RundenKonfiguration.AnzahlSpieltage"/> − höchster generierter Spieltag) weitere hinzu
    /// (je Spieltag höchstens ein Spiel pro Team; ein Freilos wird dabei konservativ wie ein Spiel gezählt).</summary>
    private static Dictionary<int, int>? VerbleibendeSpieleProTeam(
        TurnierRunde runde, IReadOnlyList<Spiel> alleSpiele, IReadOnlyList<TabellenEintrag> tabelle)
    {
        if (alleSpiele.Any(s => s.HeimMannschaftId is null || s.AuswaertsMannschaftId is null)) return null;

        var offen = alleSpiele.Where(s => !TabellenRechner.HatErgebnis(s)).ToList();
        var ergebnis = tabelle.ToDictionary(
            e => e.Mannschaft.Id,
            e => offen.Count(s => s.HeimMannschaftId == e.Mannschaft.Id || s.AuswaertsMannschaftId == e.Mannschaft.Id));

        if (runde.Rundenart == Rundenart.SchweizerSystem)
        {
            if (RundenKonfiguration.AusJson(runde.KonfigurationJson).AnzahlSpieltage is not { } anzahlSpieltage) return null;
            int generiert = alleSpiele.Select(s => s.Spieltag ?? 0).DefaultIfEmpty().Max();
            int ausstehend = Math.Max(0, anzahlSpieltage - generiert);
            foreach (var id in ergebnis.Keys) ergebnis[id] += ausstehend;
        }
        return ergebnis;
    }

    // ── Gruppe: Ergebniskombinationen der offenen Spiele, begrenzt durch Punkte-Schranken ─────────────

    /// <summary>Bis zu so vielen Ergebniskombinationen (vier fremde Spiele) wird je Team und Richtung gerechnet, darüber
    /// gilt die Punkte-Schranke (#863). In der Messung über rund 62.000 Teamstände ging dadurch kein sicherer Rang
    /// verloren, ab 5 Teams ist der gemeldete Bereich vereinzelt weiter.</summary>
    private const int HOECHSTENS_KOMBINATIONEN = 1296;

    /// <summary>Setzt je Team der Gruppe besten und schlechtesten Rang und daraus
    /// <see cref="TabellenEintrag.SicherPositioniert"/> (Issue #202 - ob der exakte Rang durch kein Ergebnis der
    /// verbleibenden Spiele mehr verändert werden kann). Ob ein Team weiterkommt, leiten die Zonen der
    /// Übergangsregeln aus diesen Rängen ab (<see cref="TabellenZonen"/>). Ohne offene Spiele ist jeder Rang final.
    /// Bleibt aus, solange ein Platz der Gruppe noch nicht aufgelöst ist.</summary>
    public static void GruppenRaengeSetzen(GruppenTabelle gruppe, IReadOnlyList<Spiel> gruppenSpiele, TabellenRegeln regeln) =>
        GruppenRaengeSetzen(gruppe, gruppenSpiele, regeln, HOECHSTENS_KOMBINATIONEN);

    /// <summary>Wie oben mit eigener Grenze für die Kombinationen – für die Tests der Schranken an kleinen Gruppen.</summary>
    internal static void GruppenRaengeSetzen(
        GruppenTabelle gruppe, IReadOnlyList<Spiel> gruppenSpiele, TabellenRegeln regeln, int hoechstensKombinationen)
    {
        // Issue #397: Solange ein Platz der Gruppe noch nicht aufgelöst ist, fehlen dessen Spiele in der
        // Rang-Prognose (Gegner unbekannt) — kein Rang darf dann als sicher gelten.
        if (gruppe.OffenePlaetze.Count > 0) return;

        var regulaere = EntscheidungsspielTrennung.Regulaer(gruppenSpiele);
        var grenzen = regeln.Entscheidungsspiele?.Grenzen(gruppe.GruppenNummer, gruppe.Tabelle.Count) ?? [];
        var stand = new GruppenStand(
            TabellenRechner.MitErgebnis(regulaere),
            [.. regulaere.Where(s => !TabellenRechner.HatErgebnis(s)
                                      && s.HeimMannschaftId.HasValue && s.AuswaertsMannschaftId.HasValue)],
            [.. gruppe.Tabelle.Select(e => e.Mannschaft)],
            regeln,
            grenzen,
            hoechstensKombinationen);

        if (stand.Offen.Count == 0)
            EndgueltigeRaengeSetzen(gruppe.Tabelle, grenzen, EntscheidungsspielTrennung.Paarungen(gruppenSpiele));

        foreach (var eintrag in gruppe.Tabelle)
        {
            int teamId = eintrag.Mannschaft.Id;
            var (bestRang, worstRang) = stand.Offen.Count == 0
                ? (eintrag.BesterRang!.Value, eintrag.SchlechtesterRang!.Value)
                : (ExtremRangErmitteln(stand, teamId, bestenfalls: true), ExtremRangErmitteln(stand, teamId, bestenfalls: false));

            // Sicher nur, wenn der feststehende Rang auch der aktuelle ist: die Platzhalter-Auflösung nimmt das Team
            // auf dem aktuellen Rang. Beide können auseinanderliegen, solange der direkte Vergleich auf ein Duell der
            // Gleichstehenden wartet, jede Ergebniskombination ihn aber schon wertet (#628).
            eintrag.SicherPositioniert = bestRang == worstRang && bestRang == eintrag.Rang;
            eintrag.BesterRang = bestRang;
            eintrag.SchlechtesterRang = worstRang;
        }
    }

    /// <summary>Was über eine Gruppe feststeht (Spiele mit Ergebnis) und was noch aussteht (offene Spiele mit
    /// zwei bekannten Teams), samt den Regeln, nach denen daraus eine Tabelle wird.</summary>
    private sealed record GruppenStand(
        IReadOnlyList<Spiel> Abgeschlossen,
        IReadOnlyList<Spiel> Offen,
        IReadOnlyList<Mannschaft> Teams,
        TabellenRegeln Regeln,
        IReadOnlyList<Platzgrenze> Grenzen,
        int HoechstensKombinationen);

    /// <summary>Ermittelt den best- bzw. schlechtestmöglichen Rang von <paramref name="teamId"/>: die eigenen offenen
    /// Spiele sind fixiert - bestenfalls gewinnt das Team alle, schlechtestenfalls verliert es alle - und werden mit
    /// einem extremen statt einem knappen Ergebnis simuliert - für das eigene Spiel gibt es nur zwei Beteiligte (das
    /// Team und den Gegner), ein extremeres Ergebnis wirkt daher immer eindeutig in dieselbe Richtung (nie schwächer).
    ///
    /// Bei mehr als <see cref="HOECHSTENS_KOMBINATIONEN"/> gilt statt der Suche die Punkte-Schranke
    /// (<see cref="RangSchrankeErmitteln"/>, #863): Sie kann einen feststehenden Rang übersehen, meldet aber nie einen
    /// zu engen Bereich.
    ///
    /// Für alle fremden offenen Spiele (die <paramref name="teamId"/> nicht betreffen) wird per Brute-Force jede
    /// Kombination aus Ausgang (Heim-/Auswärtssieg/Unentschieden) UND Tordifferenz (knapp/extrem) durchgerechnet -
    /// macht pro fremdem Spiel 6 statt 2 Varianten, insgesamt 6^n statt 2^n Kombinationen. Notwendig, weil ein
    /// fremdes Spiel einen "Umweg" über einen dritten Verein nimmt: Team X gewinnt gegen Team Y - ein knapper Sieg
    /// schadet Y kaum, ein extremer Sieg zertrümmert Ys Tordifferenz. Ob das für <paramref name="teamId"/> gut oder
    /// schlecht ist, hängt davon ab, ob teamId gerade mit X oder mit Y um einen Platz konkurriert - das kann bei
    /// jedem Aufruf anders liegen, ein pauschal "immer knapp" oder "immer extrem" für fremde Spiele ist daher in
    /// keine Richtung sicher korrekt (beide wurden ausprobiert und haben je einen der beiden Tests dazu zum
    /// Scheitern gebracht). Unentschieden ist ein eigenständiger, nicht auf einen "Sieger" reduzierbarer
    /// Ausgang und fehlte ursprünglich komplett in der Brute-Force (nur 4 Sieg-Varianten) - dadurch konnte ein Team
    /// fälschlich als SicherPositioniert gelten, obwohl erst ein Unentschieden im fremden Spiel diesen Rang absichert
    /// oder gefährdet hätte (Fund aus manuellem #206-Test: Rang 2 einer Gruppe wurde vorschnell aufgelöst, obwohl
    /// nur ein Sieg in beide Richtungen, nicht aber ein Unentschieden im offenen Fremdspiel geprüft wurde).
    /// (AD: Issue #201/#202/#205/#206, Funde aus manuellem Test).</summary>
    private static int ExtremRangErmitteln(GruppenStand stand, int teamId, bool bestenfalls)
    {
        List<Spiel> entschieden =
        [
            .. stand.Abgeschlossen,
            .. stand.Offen
                .Where(s => IstBeteiligt(s, teamId))
                .Select(s => EigenesSpielEntschieden(s, teamId, teamGewinnt: bestenfalls))
        ];
        var fremde = stand.Offen.Where(s => !IstBeteiligt(s, teamId)).ToList();

        int schranke = RangSchrankeErmitteln(stand, entschieden, fremde, teamId, bestenfalls);
        // double: 6^n passt bei vielen fremden Spielen in keinen Ganzzahltyp.
        double kombinationen = Math.Pow(_fremdSpielVarianten.Length, fremde.Count);
        return kombinationen > stand.HoechstensKombinationen
            ? schranke
            : ExtremRangSuchen(stand, entschieden, fremde, new Suche(teamId, bestenfalls, schranke, (int)kombinationen));
    }

    /// <summary>Wessen Rang in welche Richtung gesucht wird, ab welchem Rang keine Kombination mehr etwas ändern kann
    /// und wie viele es gibt.</summary>
    private sealed record Suche(int TeamId, bool Bestenfalls, int Schranke, int Kombinationen);

    private static int ExtremRangSuchen(GruppenStand stand, List<Spiel> entschieden, List<Spiel> fremde, Suche suche)
    {
        int extremRang = suche.Bestenfalls ? int.MaxValue : int.MinValue;
        for (int kombi = 0; kombi < suche.Kombinationen; kombi++)
        {
            var tabelle = TabellenRechner.TabelleBerechnen([.. entschieden, .. FremdeErgebnisse(fremde, kombi)], stand.Regeln);
            // Fehlt das Team (nur Spiele gegen einen offenen Platz ohne Namen), bleibt sein Rang offen statt sicher.
            int rang = tabelle.FirstOrDefault(e => e.Mannschaft.Id == suche.TeamId)?.Rang ?? int.MaxValue;
            // #484: Ein mögliches Entscheidungsspiel schließt beide Plätze seiner Grenze ein.
            if (rang != int.MaxValue && stand.Grenzen.Count > 0)
            {
                var (von, bis) = EntscheidungsspielBedarf.Rangbereich(tabelle, stand.Grenzen, [], rang);
                rang = suche.Bestenfalls ? von : bis;
            }
            extremRang = suche.Bestenfalls ? Math.Min(extremRang, rang) : Math.Max(extremRang, rang);

            // #427/#863: Über die Punkte-Schranke (spätestens Platz 1 bzw. der letzte Platz) hinaus geht es nicht – ist
            // sie erreicht, ändert keine weitere Kombination mehr etwas.
            if (extremRang == suche.Schranke) break;
        }
        return extremRang;
    }

    /// <summary>Rang, den das Team über die Punkte höchstens (<paramref name="bestenfalls"/>) bzw. schlimmstenfalls noch
    /// erreichen kann, wenn seine eigenen Spiele wie in <paramref name="entschieden"/> ausgehen: Jeder Rivale bekommt
    /// aus seinen offenen Spielen für sich allein das Minimum bzw. Maximum, Punktgleichheit zählt zugunsten des
    /// weiteren Bereichs. Ordnet das Regelwerk nicht zuerst nach Punkten, sagen sie nichts: Platz 1 bzw. der letzte.</summary>
    private static int RangSchrankeErmitteln(
        GruppenStand stand, List<Spiel> entschieden, List<Spiel> fremde, int teamId, bool bestenfalls)
    {
        if (!OrdnetZuerstNachPunkten(stand.Regeln)) return bestenfalls ? 1 : stand.Teams.Count;

        var tabelle = TabellenRechner.TabelleBerechnen(entschieden, stand.Regeln, teilnehmer: stand.Teams);
        int eigene = tabelle.First(e => e.Mannschaft.Id == teamId).Punkte;
        var (minProSpiel, maxProSpiel) = PunkteSpanneJeSpiel(stand.Regeln.PunkteRegel);

        return 1 + tabelle.Where(e => e.Mannschaft.Id != teamId).Count(rivale =>
        {
            int offen = fremde.Count(s => IstBeteiligt(s, rivale.Mannschaft.Id));
            return bestenfalls
                ? rivale.Punkte + offen * minProSpiel > eigene
                : rivale.Punkte + offen * maxProSpiel >= eigene;
        });
    }

    /// <summary>Ob die Punkte vor allem anderen entscheiden: ohne Regelset und mit Punktevortrag (#355) immer, sonst
    /// wenn sie das erste Kriterium sind (siehe <see cref="TabellenSortierung"/>). Entscheidet dort künftig etwas vor den
    /// Punkten, gehört es auch hierher – sonst gelten Ränge fälschlich als sicher (#863).</summary>
    private static bool OrdnetZuerstNachPunkten(TabellenRegeln regeln) =>
        regeln.RankingRegeln.Count == 0
        || regeln.Vortraege is { Count: > 0 }
        || regeln.RankingRegeln[0] is { Regelart: RankingRegelArt.Punkte, Sortierrichtung: Sortierrichtung.Absteigend };

    private static bool IstBeteiligt(Spiel spiel, int teamId) =>
        spiel.HeimMannschaftId == teamId || spiel.AuswaertsMannschaftId == teamId;

    private static Spiel EigenesSpielEntschieden(Spiel spiel, int teamId, bool teamGewinnt)
    {
        bool heimSiegt = spiel.HeimMannschaftId == teamId ? teamGewinnt : !teamGewinnt;
        return heimSiegt
            ? SpielMitErgebnis(spiel, EXTREMES_TORERGEBNIS, 0)
            : SpielMitErgebnis(spiel, 0, EXTREMES_TORERGEBNIS);
    }

    /// <summary>Die Fremdspiele mit den Ergebnissen der Kombination Nummer <paramref name="kombi"/>: deren
    /// Stellen zur Basis der Varianten-Anzahl wählen je Spiel eine Variante.</summary>
    private static List<Spiel> FremdeErgebnisse(List<Spiel> fremde, int kombi)
    {
        var ergebnisse = new List<Spiel>(fremde.Count);
        int rest = kombi;
        foreach (var s in fremde)
        {
            var (heimTore, auswaertsTore) = _fremdSpielVarianten[rest % _fremdSpielVarianten.Length];
            rest /= _fremdSpielVarianten.Length;
            ergebnisse.Add(SpielMitErgebnis(s, heimTore, auswaertsTore));
        }
        return ergebnisse;
    }

    private const int KNAPPES_TORERGEBNIS  = 1;
    private const int EXTREMES_TORERGEBNIS = 1000;
    private const int UNENTSCHIEDEN_EXTREM = 500;

    // 6 Varianten pro fremdem Spiel: Heim-/Auswärtssieg × knapp/extrem, plus Unentschieden × knapp/extrem.
    private static readonly (int HeimTore, int AuswaertsTore)[] _fremdSpielVarianten =
    [
        (KNAPPES_TORERGEBNIS, 0),
        (EXTREMES_TORERGEBNIS, 0),
        (0, KNAPPES_TORERGEBNIS),
        (0, EXTREMES_TORERGEBNIS),
        (0, 0),
        (UNENTSCHIEDEN_EXTREM, UNENTSCHIEDEN_EXTREM)
    ];

    private static Spiel SpielMitErgebnis(Spiel original, int heimTore, int auswaertsTore) => new()
    {
        Spielnummer           = original.Spielnummer,
        HeimMannschaftId      = original.HeimMannschaftId,
        HeimMannschaft        = original.HeimMannschaft,
        AuswaertsMannschaftId = original.AuswaertsMannschaftId,
        AuswaertsMannschaft   = original.AuswaertsMannschaft,
        Status                = SpielStatus.Abgeschlossen,
        Ergebnis = new SpielErgebnis
        {
            HeimToreRegulaer      = heimTore,
            AuswaertsToreRegulaer = auswaertsTore,
            EntscheidungArt       = EntscheidungArt.RegulaereSpielzeit
        }
    };
}
