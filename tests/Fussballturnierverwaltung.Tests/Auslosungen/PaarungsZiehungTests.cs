using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Ziehung von Hand in K.-o.-Runden (<c>PaarungsZiehung</c>, #618): welches Team wann gezogen werden darf,
/// wann die Schlussphase beginnt und wie die gezogenen Paarungen aussehen.</summary>
public class PaarungsZiehungTests
{
    private const string KEIN_GEGNER =
        "Für dieses Team bleibt jetzt kein regelkonformer Gegner – es kommt später an die Reihe.";

    private static readonly IReadOnlyDictionary<int, int> _keineKoepfe = new Dictionary<int, int>();

    private static RegelKontext Regeln(
        bool keinGleichesLand = false, bool keineGleicheGruppe = false, bool freilos = false, bool untererTopf = false) =>
        new(keinGleichesLand, keineGleicheGruppe, false, false, freilos, false, false, null, untererTopf);

    private static ManuelleZiehung Starten(
        RegelKontext regeln, IEnumerable<Lostopf> toepfe, IReadOnlyDictionary<int, string>? gruppen = null)
    {
        var auslosung = NeueAuslosung(Rundenart.KoRunde, Auslosungsart.Manuell, toepfe);
        return ManuelleZiehung.Starten(
            auslosung, new LosVorbereitung(regeln, gruppen ?? new Dictionary<int, string>(), _keineKoepfe),
            Qualifikanten.Keine);
    }

    private static int Idx(ManuelleZiehung z, int mannschaftId) =>
        z.Teilnehmer.Single(t => t.Eintrag.MannschaftId == mannschaftId).Index;

    private static void Ziehe(ManuelleZiehung z, int mannschaftId) => z.Waehlen(Idx(z, mannschaftId));

    private static string? Grund(ManuelleZiehung z, int mannschaftId) =>
        z.Ansage.Optionen.Single(o => o.Wert == Idx(z, mannschaftId)).SperrGrund;

    // ── Freilos ───────────────────────────────────────────────────────────────

    [Fact]
    public void EinzigesTeam_BekommtDasFreilosSofort()
    {
        var z = Starten(Regeln(freilos: true), [TopfMitTeams(1, 1, 1)]);

        z.IstFertig.Should().BeTrue();
        z.Paarungen.Should().ContainSingle().Which.IstFreilos.Should().BeTrue();
    }

    // ── Wer gezogen werden darf ───────────────────────────────────────────────

    [Fact]
    public void Ueberhang_TeamDasNurFreilosBekommenKann_IstGesperrt()
    {
        // Team 5 teilt das Land mit 1 und 2 und die Gruppe mit 3 und 4 — es trifft auf niemanden und muss das
        // Freilos bekommen. Die übrigen vier lassen sich paaren (1–3 und 2–4 oder 1–4 und 2–3).
        var toepfe = new[]
        {
            Topf(1, Eintrag(Team(1, 10)), Eintrag(Team(2, 10)), Eintrag(Team(3, 31)), Eintrag(Team(4, 32)),
                Eintrag(Team(5, 10)))
        };
        var gruppen = new Dictionary<int, string> { [1] = "X", [2] = "Y", [3] = "A", [4] = "A", [5] = "A" };
        var z = Starten(Regeln(keinGleichesLand: true, keineGleicheGruppe: true, freilos: true), toepfe, gruppen);

        z.Ansage.Text.Should().Be("Ziehe ein Team aus Topf 1");
        Grund(z, 5).Should().Be(KEIN_GEGNER);
        new[] { 1, 2, 3, 4 }.Select(id => Grund(z, id)).Should().AllBeEquivalentTo((string?)null);
    }

    [Fact]
    public void GroessererTopfDesPaars_TeamOhnePassendenGegner_IstGesperrt()
    {
        // 3 Teams gegen 2: Team 3 teilt das Land mit beiden Gegnern und bleibt übrig (Freilos).
        var toepfe = new[]
        {
            Topf(1, Eintrag(Team(1)), Eintrag(Team(2)), Eintrag(Team(3, 10))),
            Topf(2, Eintrag(Team(4, 10)), Eintrag(Team(5, 10)))
        };
        var z = Starten(Regeln(keinGleichesLand: true, freilos: true), toepfe);

        z.Ansage.Text.Should().Be("Ziehe ein Team aus Topf 1");
        Grund(z, 3).Should().Be(KEIN_GEGNER);
        Grund(z, 1).Should().BeNull();
        Grund(z, 2).Should().BeNull();
    }

    // ── Reihenfolge der Schritte ──────────────────────────────────────────────

    [Fact]
    public void EinzigesTeamImErstenTopf_MitIndexNull_WirdAlsErstesGezogen()
    {
        var z = Starten(Regeln(), [TopfMitTeams(1, 1, 1), TopfMitTeams(2, 11, 3)]);

        z.Ansage.Text.Should().Be("Ziehe ein Team aus Topf 1");
        z.Ansage.Optionen.Should().ContainSingle();
    }

    [Fact]
    public void GroessererErsterTopf_NachDenTopfpaaren_ZiehenDieUebrigenUntereinander()
    {
        var z = Starten(Regeln(), [TopfMitTeams(1, 1, 4), TopfMitTeams(2, 11, 2)]);

        Ziehe(z, 1);
        Ziehe(z, 11);
        Ziehe(z, 2);
        Ziehe(z, 12);

        z.Ansage.Text.Should().Be("Die übrigen Teams werden untereinander gezogen – ziehe ein Team");
        z.Ansage.Optionen.Select(o => o.Wert).Should().BeEquivalentTo([Idx(z, 3), Idx(z, 4)]);
    }

    // ── Paarungen ─────────────────────────────────────────────────────────────

    [Fact]
    public void GezogenePaarung_ZuerstGezogenerSpieltZuHause_IstWederFreilosNochOffen()
    {
        var z = Starten(Regeln(), [TopfMitTeams(1, 1, 2)]);
        Ziehe(z, 1);
        Ziehe(z, 2);

        var paarung = z.Paarungen.Single();

        paarung.Heim.Should().Be(Idx(z, 1));
        paarung.IstFreilos.Should().BeFalse();
        paarung.IstOffen.Should().BeFalse();
    }

    [Fact]
    public void GezogenePaarung_MitHeimrechtFuerDenUnterenTopf_IstWederFreilosNochOffen()
    {
        var z = Starten(Regeln(untererTopf: true), [TopfMitTeams(1, 1, 1), TopfMitTeams(2, 11, 1)]);
        Ziehe(z, 1);
        Ziehe(z, 11);

        var paarung = z.Paarungen.Single();

        paarung.Heim.Should().Be(Idx(z, 11));
        paarung.IstFreilos.Should().BeFalse();
        paarung.IstOffen.Should().BeFalse();
    }
}
