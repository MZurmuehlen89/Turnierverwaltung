using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Ziehung von Hand in der Gruppenphase (<c>GruppenZiehung</c>, #618): Gruppenköpfe, Durchgänge eines Topfs
/// mit mehr Teams als Gruppen, Positionen und Konföderationsverteilung.</summary>
public class GruppenZiehungTests
{
    private static readonly IReadOnlyDictionary<int, string> _keineGruppen = new Dictionary<int, string>();

    private static RegelKontext Regeln(bool keinGleichesLand = false, bool konfoederation = false) =>
        new(keinGleichesLand, false, false, false, false, konfoederation, false, null, false);

    private static ManuelleZiehung Starten(
        RegelKontext regeln, IEnumerable<Lostopf> toepfe, int gruppenAnzahl,
        Dictionary<int, int>? koepfe = null, Gruppenposition position = Gruppenposition.NachTopf)
    {
        var auslosung = NeueAuslosung(Rundenart.Gruppenphase, Auslosungsart.Manuell, toepfe, gruppenAnzahl);
        auslosung.Gruppenposition = position;
        return ManuelleZiehung.Starten(
            auslosung, new LosVorbereitung(regeln, _keineGruppen, koepfe ?? []), Qualifikanten.Keine);
    }

    private static int Idx(ManuelleZiehung z, int mannschaftId) =>
        z.Teilnehmer.Single(t => t.Eintrag.MannschaftId == mannschaftId).Index;

    private static void Ziehe(ManuelleZiehung z, int mannschaftId) => z.Waehlen(Idx(z, mannschaftId));

    private static string? Grund(ManuelleZiehung z, int wert) => z.Ansage.Optionen.Single(o => o.Wert == wert).SperrGrund;

    private static string? TeamGrund(ManuelleZiehung z, int mannschaftId) => Grund(z, Idx(z, mannschaftId));

    // ── Gruppen im Überblick ──────────────────────────────────────────────────

    [Fact]
    public void Gruppen_NummernAbEins_UndPlatzzahlAuchBeiMehrGruppenkoepfenAlsPlaetzen()
    {
        // 6 Teams, 3 Gruppen → 2 Plätze je Gruppe; drei Gruppenköpfe in Gruppe A sprengen das für diese Gruppe.
        var z = Starten(Regeln(), [TopfMitTeams(1, 1, 3), TopfMitTeams(2, 4, 3)], gruppenAnzahl: 3,
            koepfe: new Dictionary<int, int> { [1] = 0, [2] = 0, [3] = 0 });

        z.Gruppen.Select(g => g.Nr).Should().Equal(1, 2, 3);
        z.Gruppen.Select(g => g.Plaetze.Count).Should().Equal(3, 2, 2);
        z.Gruppen[0].Plaetze.Should().Equal(Idx(z, 1), Idx(z, 2), Idx(z, 3));
    }

    // ── Durchgänge eines Topfs ────────────────────────────────────────────────

    // Topf 1 hat 3 Teams für 2 Gruppen: Team 1 ist Kopf von A. Team 4 (Topf 2) ist Kopf von B und hat das Land von
    // Team 3 — Team 3 kann also nur nach A, und A ist im ersten Durchgang schon durch Team 1 besetzt.
    private static ManuelleZiehung ZweiDurchgaenge() =>
        Starten(Regeln(keinGleichesLand: true),
            [Topf(1, Eintrag(Team(1)), Eintrag(Team(2)), Eintrag(Team(3, 10))),
             Topf(2, Eintrag(Team(4, 10)), Eintrag(Team(5)))],
            gruppenAnzahl: 2, koepfe: new Dictionary<int, int> { [1] = 0, [4] = 1 });

    [Fact]
    public void Durchgang_TeamOhneGruppeInDiesemDurchgang_IstGesperrtUndKommtImNaechstenDran()
    {
        var z = ZweiDurchgaenge();

        z.Ansage.Text.Should().Be("Ziehe ein Team aus Topf 1");
        TeamGrund(z, 3).Should().Be(
            "Für dieses Team bleibt in diesem Durchgang keine Gruppe – es kommt im nächsten an die Reihe.");
        TeamGrund(z, 2).Should().BeNull();
    }

    [Fact]
    public void Durchgang_ZweiterDurchgang_ZaehltNurDieTeamsDesZweitenDurchgangs()
    {
        var z = ZweiDurchgaenge();
        Ziehe(z, 2);
        Grund(z, 1).Should().StartWith("Gruppe A hat in diesem Durchgang schon ein Team aus Topf 1");
        z.Waehlen(2);

        TeamGrund(z, 3).Should().BeNull();
        Ziehe(z, 3);

        Grund(z, 1).Should().BeNull();
        Grund(z, 2).Should().StartWith("Kein gleiches Land");
        z.Waehlen(1);
        Ziehe(z, 5);
        z.Waehlen(1);
        z.IstFertig.Should().BeTrue();
        z.Gruppen[0].Plaetze.Should().Equal(Idx(z, 1), Idx(z, 3), Idx(z, 5));
    }

    // ── Positionen ────────────────────────────────────────────────────────────

    [Fact]
    public void Topf1Fest_NurTopf1HatFestePositionen_AllesAndereWirdGezogen()
    {
        var z = Starten(Regeln(), [TopfMitTeams(1, 1, 2), TopfMitTeams(2, 3, 2)], gruppenAnzahl: 2,
            position: Gruppenposition.Topf1Fest);

        Ziehe(z, 1);
        z.Waehlen(2);
        z.Ansage.Art.Should().Be(ZiehungsSchrittArt.Team);
        z.Gruppen[1].Plaetze[0].Should().Be(Idx(z, 1));
        Ziehe(z, 2);
        z.Waehlen(1);
        z.Gruppen[0].Plaetze[0].Should().Be(Idx(z, 2));

        Ziehe(z, 3);
        z.Waehlen(2);

        z.Ansage.Art.Should().Be(ZiehungsSchrittArt.Position);
        z.Ansage.Gruppe.Should().Be(2);
        z.Ansage.Text.Should().Be("Team 3 kommt in Gruppe B – ziehe die Position");
        Grund(z, 1).Should().Be("Position 1 ist in Gruppe B schon vergeben.");
        z.Waehlen(2);
        z.Gruppen[1].Plaetze.Should().Equal(Idx(z, 1), Idx(z, 3));
    }

    // ── Konföderationsverteilung ──────────────────────────────────────────────

    private static Mannschaft TeamIm(int id, int landId, int verbandId) =>
        new() { Id = id, Name = $"Team {id}", LandId = landId, Land = new Land { Id = landId, VerbandId = verbandId } };

    [Fact]
    public void Konfoederationsverteilung_VolleGruppe_NenntDenGrundGanz()
    {
        var toepfe = new[]
        {
            Topf(1, Eintrag(TeamIm(1, 10, 1)), Eintrag(TeamIm(2, 20, 2))),
            Topf(2, Eintrag(TeamIm(3, 30, 1)), Eintrag(TeamIm(4, 40, 3)))
        };
        var z = Starten(Regeln(konfoederation: true), toepfe, gruppenAnzahl: 2);
        Ziehe(z, 1);
        z.Waehlen(1);
        Ziehe(z, 2);
        z.Waehlen(2);

        Ziehe(z, 3);

        Grund(z, 1).Should().Be("Konföderationsverteilung: Gruppe A hat schon so viele Teams dieses " +
                                "Kontinentalverbands, wie eine Gruppe haben darf.");
    }
}
