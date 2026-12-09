using System.Text.RegularExpressions;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>Invarianten eines Spielplans mit Spieltagen und seiner Tabelle (Liga, Schweizer System; #560, #773) —
/// die Fachprüfungen, die vorher die GUI-Tests über Bildschirmzeilen machten.</summary>
internal static class SpielplanInvarianten
{
    private static IEnumerable<int> Teams(Spiel s) => [s.HeimMannschaftId!.Value, s.AuswaertsMannschaftId!.Value];

    /// <summary>Genau <paramref name="spieltage"/> Spieltage; an jedem spielt jedes der <paramref name="teams"/>
    /// genau einmal.</summary>
    public static void JedesTeamEinmalJeSpieltag(IReadOnlyList<Spiel> spiele, IReadOnlySet<int> teams, int spieltage)
    {
        var jeSpieltag = spiele.GroupBy(s => s.Spieltag).ToList();
        jeSpieltag.Should().HaveCount(spieltage);
        foreach (var spieltag in jeSpieltag)
            spieltag.SelectMany(Teams).Should().BeEquivalentTo(teams, "an Spieltag {0} spielt jedes Team genau einmal", spieltag.Key);
    }

    /// <summary>Jedes Paar (Heim, Auswärts) kommt genau einmal vor: Bei n Teams sind das n·(n−1) Spiele, jeder gegen
    /// jeden mit beiden Heimrechten.</summary>
    public static void JedesPaarHinUndZurueck(IReadOnlyList<Spiel> spiele, int teams)
    {
        spiele.Should().HaveCount(teams * (teams - 1));
        spiele.Select(s => (s.HeimMannschaftId, s.AuswaertsMannschaftId)).Should().OnlyHaveUniqueItems(
            "jedes Paar spielt einmal mit jedem Heimrecht");
    }

    /// <summary>Im Schweizer System trifft kein Paar zweimal aufeinander, gleich welches Heimrecht.</summary>
    public static void KeinePaarungWiederholt(IReadOnlyList<Spiel> spiele) =>
        spiele.Select(s => (Math.Min(s.HeimMannschaftId!.Value, s.AuswaertsMannschaftId!.Value),
                Math.Max(s.HeimMannschaftId.Value, s.AuswaertsMannschaftId.Value)))
            .Should().OnlyHaveUniqueItems("im Schweizer System trifft kein Paar zweimal aufeinander");

    /// <summary>Kein Team spielt mehr als <paramref name="hoechstensInFolge"/>-mal hintereinander zu Hause bzw.
    /// auswärts (#568).</summary>
    public static void HeimAuswaertsImWechsel(IReadOnlyList<Spiel> spiele, IReadOnlySet<int> teams, int hoechstensInFolge)
    {
        var nachSpieltag = spiele.OrderBy(s => s.Spieltag).ToList();
        foreach (int team in teams)
        {
            string folge = string.Concat(nachSpieltag
                .Where(s => Teams(s).Contains(team))
                .Select(s => s.HeimMannschaftId == team ? 'H' : 'A'));
            int laengsteSerie = Regex.Matches(folge, "H+|A+").Max(m => m.Length);
            laengsteSerie.Should().BeLessThanOrEqualTo(hoechstensInFolge, "Team {0} spielt {1}", team, folge);
        }
    }

    /// <summary>Genau die Teams aus <paramref name="spieleJeTeam"/> mit so vielen Spielen; je Zeile S+U+N = Sp und
    /// Pkt = 3·S + U; über alle Zeilen so viele Tore wie Gegentore.</summary>
    public static void TabelleStimmig(IReadOnlyList<TabellenEintrag> tabelle, IReadOnlyDictionary<int, int> spieleJeTeam)
    {
        tabelle.Select(e => e.Mannschaft.Id).Should().BeEquivalentTo(spieleJeTeam.Keys);
        foreach (var e in tabelle)
        {
            e.Spiele.Should().Be(spieleJeTeam[e.Mannschaft.Id], e.Mannschaft.Name);
            (e.Siege + e.Unentschieden + e.Niederlagen).Should().Be(e.Spiele, e.Mannschaft.Name);
            e.Punkte.Should().Be(3 * e.Siege + e.Unentschieden, e.Mannschaft.Name);
        }
        tabelle.Sum(e => e.Tore).Should().Be(tabelle.Sum(e => e.Gegentore), "jedes Tor ist ein Gegentor");
    }
}
