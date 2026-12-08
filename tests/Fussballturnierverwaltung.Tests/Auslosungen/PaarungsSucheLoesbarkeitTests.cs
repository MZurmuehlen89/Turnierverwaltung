using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Wann die Paarungssuche (<c>PaarungsSuche</c>, #618) „lösbar“, „unlösbar“ und „unklar“ meldet: die Ziehung von
/// Hand startet bei „lösbar“ und „unklar“ und lehnt nur „unlösbar“ ab; die automatische Auslosung braucht „lösbar“.
/// Die Teams eines Topfs stehen alle im Überhang, dürfen sich also alle treffen, solange die Länder verschieden sind.</summary>
public class PaarungsSucheLoesbarkeitTests
{
    private static readonly IReadOnlyDictionary<int, string> _ohneGruppen = new Dictionary<int, string>();

    private static RegelKontext Regeln() =>
        new(KeinGleichesLand: true, KeineGleicheGruppe: false, HeimrechtNachLos: false, HeimrechtNachSetzliste: false,
            FreilosMoeglich: true, Konfoederationsverteilung: false, MitRueckspiel: false);

    private static Lostopf EinTopf(IEnumerable<int> laender) =>
        Topf(1, [.. laender.Select((land, i) => Eintrag(Team(i + 1, land)))]);

    private static Auslosung Runde(params Lostopf[] toepfe) =>
        NeueAuslosung(Rundenart.KoRunde, Auslosungsart.NachToepfen, toepfe);

    private static LosVorbereitung Vorbereitung() => new(Regeln(), _ohneGruppen, new Dictionary<int, int>());

    // ── Unlösbar ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(1, 1, 1, 1, 2)]       // ungerade: vier aus einem Land und eines dazu — höchstens ein Paar, ein Freilos
    [InlineData(1, 1, 1, 1, 1)]       // ungerade: alle aus einem Land — kein einziges Paar, aber nur ein Freilos
    [InlineData(1, 1, 1, 1, 1, 2)]    // gerade: fünf aus einem Land
    [InlineData(1, 1, 1, 1, 2, 3)]    // gerade: vier aus einem Land gegen zwei andere
    public void ZiehungVonHand_UnloesbareTeams_StartetNicht(params int[] laender)
    {
        var start = () => ManuelleZiehung.Starten(Runde(EinTopf(laender)), Vorbereitung(), Qualifikanten.Keine);

        start.Should().Throw<InvalidOperationException>().WithMessage("Keine gültige Auslosung*");
    }

    [Fact]
    public void ZiehungVonHand_LoesbareTeamsMitFreilos_StartetUndVergibtDasFreilosAmEnde()
    {
        // Land 1 hat drei Teams, Land 2 und 3 je eines: drei Paare gibt es nicht, aber zwei Paare und ein Freilos.
        var z = ManuelleZiehung.Starten(Runde(EinTopf([1, 1, 1, 2, 3])), Vorbereitung(), Qualifikanten.Keine);

        z.IstFertig.Should().BeFalse();
        z.Ansage.Art.Should().Be(ZiehungsSchrittArt.Team);
    }

    // ── Unklar: Suchgrenze ────────────────────────────────────────────────────

    // 21 von 40 Teams aus einem Land: mehr als die Hälfte, nie lösbar — die Suche erreicht den Beweis aber nicht
    // innerhalb ihrer Grenze und meldet „unklar“. Die Ziehung von Hand lässt das zu, die automatische Auslosung nicht.
    private static IEnumerable<int> ZuVieleAusEinemLand(int ausEinemLand = 21, int uebrige = 19) =>
        Enumerable.Repeat(100, ausEinemLand).Concat(Enumerable.Range(1, uebrige));

    // Die Zahl der möglichen Gegner des ersten Teams ist mal ungerade, mal gerade — „unklar“ darf nicht davon abhängen,
    // wie oft die Suche an der Grenze abbricht.
    [Theory]
    [InlineData(21, 19)]
    [InlineData(22, 20)]
    [InlineData(24, 18)]
    public void ZiehungVonHand_SuchgrenzeErreicht_UnklarGiltAlsLoesbar(int ausEinemLand, int uebrige)
    {
        var start = () => ManuelleZiehung.Starten(
            Runde(EinTopf(ZuVieleAusEinemLand(ausEinemLand, uebrige))), Vorbereitung(), Qualifikanten.Keine);

        start.Should().NotThrow();
    }

    [Fact]
    public void AutomatischeAuslosung_SuchgrenzeErreicht_GiltAlsGescheitert()
    {
        var ausloesen = () => Losverfahren.Ausloesen(
            Runde(EinTopf(ZuVieleAusEinemLand())), Vorbereitung(), new Random(1));

        ausloesen.Should().Throw<InvalidOperationException>().WithMessage("Keine gültige Auslosung gefunden*");
    }

    // ── Gefundene Paarung ist vollständig ─────────────────────────────────────

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void AutomatischeAuslosung_MitSackgassen_PaartJedesTeamGenauEinmalMitHoechstensEinemFreilos(int startwert)
    {
        // Sieben Teams, drei aus Land 1: wer zuerst zu früh mit seinesgleichen scheitern würde, zwingt die Suche zum
        // Zurücknehmen; am Ende muss jedes Team in genau einer Paarung stehen.
        var ergebnisse = Losverfahren.Ausloesen(Runde(EinTopf([1, 1, 1, 2, 2, 3, 3])), Vorbereitung(), new Random(startwert));

        var teams = ergebnisse.SelectMany(e => new[] { e.HeimMannschaftId, e.AuswaertsMannschaftId }).OfType<int>().ToList();
        teams.Should().BeEquivalentTo([1, 2, 3, 4, 5, 6, 7]);
        ergebnisse.Count(e => e.IstFreilos).Should().Be(1);
        ergebnisse.Where(e => !e.IstFreilos).Should().OnlyContain(e => LandVon(e.HeimMannschaftId) != LandVon(e.AuswaertsMannschaftId));
    }

    // Land und Gruppe verbieten zusammen so viele Paare, dass die Suche bei etlichen Startwerten erst ein Freilos
    // versucht, damit scheitert, und dann mit einem anderen Team als Freilos aufgeht: das gescheiterte darf nicht stehen
    // bleiben.
    [Fact]
    public void AutomatischeAuslosung_GescheitertesFreilosVersuch_BleibtNichtStehen()
    {
        int[] laender = [0, 1, 2, 2, 2, 2, 1];
        string[] gruppen = ["A", "B", "B", "C", "C", "C", "C"];
        var regeln = Regeln() with { KeineGleicheGruppe = true };
        var gruppeJeTeam = gruppen.Select((g, i) => (Id: i + 1, Gruppe: g)).ToDictionary(x => x.Id, x => x.Gruppe);
        var vorbereitung = new LosVorbereitung(regeln, gruppeJeTeam, new Dictionary<int, int>());

        for (int startwert = 1; startwert <= 40; startwert++)
        {
            var ergebnisse = Losverfahren.Ausloesen(Runde(EinTopf(laender)), vorbereitung, new Random(startwert));

            ergebnisse.Count(e => e.IstFreilos).Should().Be(1, $"Startwert {startwert}");
            ergebnisse.SelectMany(e => new[] { e.HeimMannschaftId, e.AuswaertsMannschaftId }).OfType<int>()
                .Should().BeEquivalentTo([1, 2, 3, 4, 5, 6, 7], $"Startwert {startwert}");
        }
    }

    private static int LandVon(int? teamId) => new[] { 1, 1, 1, 2, 2, 3, 3 }[teamId!.Value - 1];
}
