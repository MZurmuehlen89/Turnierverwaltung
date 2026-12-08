using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Das Los beim Heimrecht und die Länderprüfung der Topf-Zuordnung in <see cref="Losverfahren"/> (#618).
/// Wer bei gleichem Rang gelost zu Hause spielt, steht je Startwert fest (wie in <see cref="PaarungsSucheTests"/>, #502):
/// ein Umbau darf die Reihenfolge der gezogenen Zufallszahlen nicht verändern.</summary>
public class LosverfahrenHeimrechtLandTests
{
    private static readonly IReadOnlyDictionary<int, string> _ohneGruppen = new Dictionary<int, string>();

    private static RegelKontext Regeln(
        bool keinGleichesLand = false, bool nachLos = false, bool untererTopf = false, Spielklassen? unterklassige = null) =>
        new(keinGleichesLand, false, nachLos, false, false, false, false, unterklassige, untererTopf);

    private static List<AuslosungsErgebnis> Ausloesen(
        Rundenart rundenart, Auslosungsart art, RegelKontext regeln, int startwert, params Lostopf[] toepfe) =>
        Losverfahren.Ausloesen(
            NeueAuslosung(rundenart, art, toepfe),
            new LosVorbereitung(regeln, _ohneGruppen, new Dictionary<int, int>()), new Random(startwert));

    // Heim der einen Paarung zweier gleichrangiger Teams, für die Startwerte 1 bis 12.
    private static string HeimJeStartwert(RegelKontext regeln) =>
        string.Join(" ", Enumerable.Range(1, 12).Select(startwert =>
            Ausloesen(Rundenart.KoRunde, Auslosungsart.NachToepfen, regeln, startwert, TopfMitTeams(1, 1, 2))
                .Single().HeimMannschaftId));

    // ── Heimrecht nach Los ────────────────────────────────────────────────────

    [Fact]
    public void HeimrechtNachLos_GleicherTopf_LosEntscheidet() =>
        HeimJeStartwert(Regeln(nachLos: true)).Should().Be("1 2 1 2 2 1 2 2 2 1 2 2");

    [Fact]
    public void HeimrechtFuerUnterenTopf_ZweiTeamsDesselbenTopfs_LosEntscheidet() =>
        HeimJeStartwert(Regeln(untererTopf: true)).Should().Be("1 2 1 2 2 1 2 2 2 1 2 2");

    [Fact]
    public void HeimrechtFuerUnterklassige_GleicheKlasse_LosEntscheidet()
    {
        var klassen = new Spielklassen(new Dictionary<int, int> { [1] = 4, [2] = 4 }, Profigrenze: 2);

        HeimJeStartwert(Regeln(unterklassige: klassen)).Should().Be("1 2 1 2 2 1 2 2 2 1 2 2");
    }

    // ── Topf-Zuordnung: Länderverteilung ──────────────────────────────────────

    private static Lostopf TopfMitLaendern(int reihenfolge, int ersteId, params int[] laender) =>
        Topf(reihenfolge, [.. laender.Select((land, i) => Eintrag(Team(ersteId + i, land)))]);

    [Theory]
    [InlineData(1, "Topf 1 enthält 3 von 4 Mannschaften aus demselben Land. " +
                   "Mit der Regel 'Kein gleiches Land' darf höchstens die Hälfte eines Topfs aus einem Land kommen.")]
    [InlineData(2, "Topf 2 enthält 3 von 4 Mannschaften aus demselben Land. " +
                   "Mit der Regel 'Kein gleiches Land' darf höchstens die Hälfte eines Topfs aus einem Land kommen.")]
    public void TopfZuordnung_MehrAlsDieHaelfteAusEinemLand_NenntDenTopf(int zuvieleImTopf, string meldung)
    {
        Lostopf[] toepfe =
        [
            TopfMitLaendern(1, 1, zuvieleImTopf == 1 ? [1, 1, 1, 2] : [1, 2, 3, 4]),
            TopfMitLaendern(2, 5, zuvieleImTopf == 2 ? [5, 5, 5, 6] : [5, 6, 7, 8])
        ];

        var ausloesen = () => Ausloesen(Rundenart.TopfLiga, Auslosungsart.TopfZuordnung, Regeln(keinGleichesLand: true), 1, toepfe);

        ausloesen.Should().Throw<InvalidOperationException>().WithMessage(meldung);
    }

    [Fact]
    public void TopfZuordnung_GenauDieHaelfteAusEinemLand_WirdAuslosbarUndFortlaufendNummeriert()
    {
        Lostopf[] toepfe =
        [
            TopfMitLaendern(1, 1, 1, 1, 2, 3),
            TopfMitLaendern(2, 5, 4, 4, 5, 6)
        ];

        var paarungen = Ausloesen(Rundenart.TopfLiga, Auslosungsart.TopfZuordnung, Regeln(keinGleichesLand: true), 1, toepfe);

        paarungen.Select(p => p.PaarungsNummer).Should().Equal(Enumerable.Range(1, paarungen.Count));
    }
}
