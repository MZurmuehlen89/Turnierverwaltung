using FluentAssertions;
using Fussballturnierverwaltung.Application.Spielplan;

namespace Fussballturnierverwaltung.Tests.Spielplan;

/// <summary>Die schrittweise Verteilung der <see cref="SpieltagZerlegung"/> (#616), über deren öffentlichen Einstieg:
/// ohne gleiche Heim-/Auswärtsbilanz wird immer schrittweise verteilt. Geprüft werden die Spieltagzahl bei ungleicher
/// Spielanzahl, das Zurücknehmen einer Sackgasse und der Abbruch an der Knotengrenze.</summary>
public class SchrittweiseZerlegungTests
{
    private static List<(int Heim, int Gast)> JederGegenJeden(int teams) =>
        [.. Enumerable.Range(1, teams).SelectMany(a => Enumerable.Range(a + 1, teams - a).Select(b => (a, b)))];

    private static void SollteJedePaarungEinmalUndJedenSpieltagOhneDoppelspielVerteilen(
        int[]? spieltagJePaarung, IReadOnlyList<(int Heim, int Gast)> paarungen, int erwarteteSpieltage)
    {
        spieltagJePaarung.Should().NotBeNull();
        spieltagJePaarung!.Should().HaveCount(paarungen.Count);
        spieltagJePaarung.Distinct().Should().BeEquivalentTo(Enumerable.Range(1, erwarteteSpieltage));
        foreach (var tag in spieltagJePaarung.Distinct())
        {
            var teams = Enumerable.Range(0, paarungen.Count).Where(i => spieltagJePaarung[i] == tag)
                .SelectMany(i => new[] { paarungen[i].Heim, paarungen[i].Gast }).ToList();
            teams.Should().OnlyHaveUniqueItems($"ein Team spielt an Spieltag {tag} höchstens einmal");
        }
    }

    [Fact]
    public void UngleicheSpielanzahl_BrauchtSoVieleSpieltageWieDasSpielreichsteTeam()
    {
        // 1 – 2 – 3: Team 2 spielt zweimal, die anderen je einmal.
        var paarungen = new List<(int Heim, int Gast)> { (1, 2), (2, 3) };

        var spieltage = SpieltagZerlegung.Zerlegen(paarungen, new Random(1));

        SollteJedePaarungEinmalUndJedenSpieltagOhneDoppelspielVerteilen(spieltage, paarungen, erwarteteSpieltage: 2);
    }

    [Theory]
    [InlineData(6, 32)]
    [InlineData(8, 35)]
    public void JederGegenJeden_EinVersuchJeStartwert_VerteiltGueltigUndNimmtSackgassenZurueck(int teams, int erwartetErfolgreich)
    {
        // Jeder Spieltag muss ein perfektes Matching sein. Die zufällige Reihenfolge läuft oft in eine Sackgasse, aus der
        // nur das Zurücknehmen der zuletzt gewählten Paarung herausführt; wie viele der 40 Versuche gelingen, hängt davon
        // ab und ist je Startwert fest. Ändert sich die Reihenfolge der Zufallsziehungen bewusst, werden die Zahlen neu gemessen
        // (wie die Fingerabdrücke in SpieltagZerlegungTests).
        var paarungen = JederGegenJeden(teams);
        int erfolgreich = 0;

        for (int startwert = 1; startwert <= 40; startwert++)
        {
            var spieltage = SpieltagZerlegung.Zerlegen(paarungen, new Random(startwert), maxVersuche: 1);
            if (spieltage is null) continue;

            erfolgreich++;
            SollteJedePaarungEinmalUndJedenSpieltagOhneDoppelspielVerteilen(spieltage, paarungen, erwarteteSpieltage: teams - 1);
        }

        erfolgreich.Should().Be(erwartetErfolgreich);
    }

    [Fact]
    public void UnverteilbarerPlanMitVielenWegen_BrichtAnDerKnotengrenzeMitNullAb()
    {
        // Fünfzehn Teams: kein Spieltag kann alle paaren (ungerade Zahl); das Durchprobieren aller Wege überschreitet
        // die Knotengrenze — dann gibt es keine Verteilung.
        var paarungen = JederGegenJeden(15);

        SpieltagZerlegung.Zerlegen(paarungen, new Random(1), maxVersuche: 2).Should().BeNull();
    }
}
