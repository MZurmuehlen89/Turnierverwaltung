using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Die Gruppenverteilung (<c>GruppenAuslosung</c>, #618) über ihre beiden Zugänge: die automatische Auslosung
/// (<see cref="Losverfahren"/>) braucht eine gefundene Verteilung, die Ziehung von Hand startet auch bei „unklar“.</summary>
public class GruppenAuslosungTests
{
    private static readonly IReadOnlyDictionary<int, string> _ohneGruppen = new Dictionary<int, string>();

    private static RegelKontext Regeln() =>
        new(KeinGleichesLand: true, KeineGleicheGruppe: false, HeimrechtNachLos: false, HeimrechtNachSetzliste: false,
            FreilosMoeglich: false, Konfoederationsverteilung: false, MitRueckspiel: false);

    private static Auslosung Gruppenphase(Auslosungsart art, int gruppen, params Lostopf[] toepfe) =>
        NeueAuslosung(Rundenart.Gruppenphase, art, toepfe, gruppen);

    private static LosVorbereitung Vorbereitung(Dictionary<int, int>? koepfe = null) =>
        new(Regeln(), _ohneGruppen, koepfe ?? []);

    // ── Suchgrenze ────────────────────────────────────────────────────────────

    // 8 Gruppen, 4 Töpfe zu je 8 Teams, neun Teams aus einem Land: neun Gruppen wären nötig, es gibt acht. Bewiesen wird
    // das erst nach dem Durchprobieren sehr vieler Verteilungen — die Suche bricht an ihrer Grenze ab und meldet „unklar“.
    private static Lostopf[] NeunTeamsAusEinemLand()
    {
        int[] vonLandA = [1, 2, 9, 10, 17, 18, 25, 26, 27];
        return [.. Enumerable.Range(0, 4).Select(t => Topf(t + 1,
            [.. Enumerable.Range(t * 8 + 1, 8).Select(id => Eintrag(Team(id, vonLandA.Contains(id) ? 100 : id)))]))];
    }

    [Fact]
    public void AutomatischeAuslosung_SuchgrenzeErreicht_GiltAlsGescheitert()
    {
        var ausloesen = () => Losverfahren.Ausloesen(
            Gruppenphase(Auslosungsart.NachToepfen, 8, NeunTeamsAusEinemLand()), Vorbereitung(), new Random(1));

        ausloesen.Should().Throw<InvalidOperationException>().WithMessage("Keine gültige Gruppenauslosung gefunden*");
    }

    [Fact]
    public void ZiehungVonHand_SuchgrenzeErreicht_UnklarGiltAlsLoesbar()
    {
        var start = () => ManuelleZiehung.Starten(
            Gruppenphase(Auslosungsart.Manuell, 8, NeunTeamsAusEinemLand()), Vorbereitung(), Qualifikanten.Keine);

        start.Should().NotThrow();
    }

    // ── Vorgesetzte Teams in der Vorausschau ──────────────────────────────────

    [Fact]
    public void GruppenkopfImSpaeterenTopf_TeamMitGleichemLand_KommtInDieAndereGruppe()
    {
        // Team 3 ist Kopf von Gruppe A und hat das Land von Team 1: Team 1 kann nur nach B, Team 2 nach A.
        Lostopf[] toepfe =
        [
            Topf(1, Eintrag(Team(1, 10)), Eintrag(Team(2))),
            Topf(2, Eintrag(Team(3, 10)), Eintrag(Team(4)))
        ];
        var koepfe = new Dictionary<int, int> { [3] = 0 };

        var start = () => ManuelleZiehung.Starten(
            Gruppenphase(Auslosungsart.Manuell, 2, toepfe), Vorbereitung(koepfe), Qualifikanten.Keine);
        var ergebnisse = Losverfahren.Ausloesen(
            Gruppenphase(Auslosungsart.NachToepfen, 2, toepfe), Vorbereitung(koepfe), new Random(1));

        start.Should().NotThrow();
        GruppeVon(ergebnisse, 3).Should().Be(1);
        GruppeVon(ergebnisse, 1).Should().Be(2);
        GruppeVon(ergebnisse, 2).Should().Be(1);
        GruppeVon(ergebnisse, 4).Should().Be(2);
    }

    private static int GruppeVon(IEnumerable<AuslosungsErgebnis> ergebnisse, int mannschaftId) =>
        ergebnisse.Single(e => e.HeimMannschaftId == mannschaftId).PaarungsNummer;

    // ── Ziehung je Startwert ──────────────────────────────────────────────────

    [Fact]
    public void AutomatischeAuslosung_VerteilungJeStartwertFest()
    {
        Lostopf[] toepfe = [TopfMitTeams(1, 1, 4), TopfMitTeams(2, 5, 4)];

        var verteilung = Enumerable.Range(1, 6).Select(startwert =>
            string.Join("", Losverfahren
                .Ausloesen(Gruppenphase(Auslosungsart.NachToepfen, 4, toepfe), Vorbereitung(), new Random(startwert))
                .OrderBy(e => e.HeimMannschaftId).Select(e => e.PaarungsNummer)));

        verteilung.Should().Equal("21343214", "32141243", "23413124", "34211243", "32142314", "31424321");
    }
}
