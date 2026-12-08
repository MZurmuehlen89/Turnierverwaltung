using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Was vor jedem Losen geschieht (<see cref="AuslosungsVorbereitung"/>, #618): Sperre für beendete
/// Auslosungen, Gruppenköpfe einlegen und speichern, Gruppe je Mannschaft aus der letzten Gruppenphase, wirksame
/// Regeln.</summary>
public class AuslosungsVorbereitungTests
{
    private sealed class ZaehlendesRepository : FakeAuslosungRepository
    {
        public int Aktualisierungen { get; private set; }

        public override Task AktualisierenAsync(Auslosung e, CancellationToken ct = default)
        {
            Aktualisierungen++;
            return base.AktualisierenAsync(e, ct);
        }
    }

    private readonly ZaehlendesRepository _repo = new();
    private readonly FakeTurnierRundeRepository _runden = new();
    private readonly FakeRanglisteRepository _ranglisten = new();

    private AuslosungsVorbereitung Vorbereitung()
    {
        var pruefung = new AuslosungsPruefung(new FakeVerbandsQuoteRepository(), new FakeLandesQuoteRepository(), new AuslosungsValidator());
        return new AuslosungsVorbereitung(_repo, _runden, pruefung, _ranglisten);
    }

    private static TurnierRunde Runde(int id, int reihenfolge, Rundenart art) =>
        new() { Id = id, TurnierInstanzId = 42, Name = $"Runde {id}", Rundenart = art, Reihenfolge = reihenfolge, RegelwerkId = 1 };

    // K.-o.-Runde (Id 7, Reihenfolge 3) nach zwei Gruppenphasen (Id 1 und 2); „Keine gleiche Gruppe“ ist angehakt.
    private Auslosung KoRundeNachGruppenphasen(params LostopfEintrag[] topf1)
    {
        var auslosung = NeueAuslosung(Rundenart.KoRunde, Auslosungsart.NachToepfen, [Topf(1, topf1), TopfMitTeams(2, 50, 2)]);
        auslosung.TurnierRunde.Reihenfolge = 3;
        auslosung.TurnierRunde.TurnierInstanzId = 42;
        auslosung.Regeln.Add(new AuslosungsRegel
        {
            AuslosungId = auslosung.Id, Regelart = AuslosungsRegelArt.KeineGleicheGruppe, Beschreibung = "x", IstAktiv = true
        });
        _runden.Speichern(Runde(1, 1, Rundenart.Gruppenphase), Runde(2, 2, Rundenart.Gruppenphase), auslosung.TurnierRunde);
        _repo.Speichern(auslosung);
        return auslosung;
    }

    private void AbgeschlosseneGruppenauslosung(int id, int rundeId, params (int Nummer, int Heim)[] gruppen)
    {
        var gruppenAuslosung = new Auslosung
        {
            Id = id, TurnierInstanzId = 42, TurnierRundeId = rundeId, Status = AuslosungsStatus.Abgeschlossen,
            Ergebnisse = [.. gruppen.Select(g => new AuslosungsErgebnis { PaarungsNummer = g.Nummer, HeimMannschaftId = g.Heim })]
        };
        _repo.Speichern(gruppenAuslosung);
    }

    // ── Sperre ──────────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Vorbereiten_AbgeschlosseneAuslosung_MeldungNenntDurchfuehrungUndZuruecksetzen()
    {
        var auslosung = KoRundeNachGruppenphasen(Eintrag(Team(1)), Eintrag(Team(2)));
        auslosung.Status = AuslosungsStatus.Abgeschlossen;

        var vorbereiten = () => Vorbereitung().VorbereitenAsync(auslosung, default);

        await vorbereiten.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Eine abgeschlossene Auslosung kann nicht durchgeführt werden. Bitte zuerst zurücksetzen.");
    }

    [Fact]
    public async Task Vorbereiten_AbgebrocheneAuslosung_MeldungNenntDurchfuehrung()
    {
        var auslosung = KoRundeNachGruppenphasen(Eintrag(Team(1)), Eintrag(Team(2)));
        auslosung.Status = AuslosungsStatus.Abgebrochen;

        var vorbereiten = () => Vorbereitung().VorbereitenAsync(auslosung, default);

        await vorbereiten.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Eine abgebrochene Auslosung kann nicht durchgeführt werden.");
    }

    // ── Gruppe je Mannschaft ────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Vorbereiten_ZweiGruppenphasen_GruppeKommtAusDerLetztenVorhergehenden()
    {
        var auslosung = KoRundeNachGruppenphasen(Eintrag(Team(1)), Eintrag(Team(2)));
        AbgeschlosseneGruppenauslosung(11, 1, (1, 2), (2, 1));   // frühere Gruppenphase: Team 2 in A, Team 1 in B
        AbgeschlosseneGruppenauslosung(12, 2, (1, 1), (3, 2));   // letzte Gruppenphase: Team 1 in A, Team 2 in C

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.GruppeJeMannschaft.Should().BeEquivalentTo(new Dictionary<int, string> { [1] = "A", [2] = "C" });
        vorbereitung.Regeln.KeineGleicheGruppe.Should().BeTrue();
    }

    [Fact]
    public async Task Vorbereiten_GruppenphaseNachDerRunde_WirdNichtGenommen()
    {
        var auslosung = KoRundeNachGruppenphasen(Eintrag(Team(1)), Eintrag(Team(2)));
        _runden.Speichern(Runde(3, 4, Rundenart.Gruppenphase));
        AbgeschlosseneGruppenauslosung(11, 2, (1, 1), (2, 2));
        AbgeschlosseneGruppenauslosung(13, 3, (4, 1), (5, 2));

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.GruppeJeMannschaft.Should().BeEquivalentTo(new Dictionary<int, string> { [1] = "A", [2] = "B" });
    }

    [Fact]
    public async Task Vorbereiten_OhneVorhergehendeGruppenphase_KeineGruppen()
    {
        var auslosung = KoRundeNachGruppenphasen(Eintrag(Team(1)), Eintrag(Team(2)));
        auslosung.TurnierRunde.Reihenfolge = 0;   // vor beiden Gruppenphasen
        AbgeschlosseneGruppenauslosung(11, 1, (1, 1));

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.GruppeJeMannschaft.Should().BeEmpty();
    }

    [Fact]
    public async Task Vorbereiten_GruppenphaseOhneAbgeschlosseneAuslosung_KeineGruppen()
    {
        var auslosung = KoRundeNachGruppenphasen(Eintrag(Team(1)), Eintrag(Team(2)));

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.GruppeJeMannschaft.Should().BeEmpty();
    }

    [Fact]
    public async Task Vorbereiten_OhneRegelKeineGleicheGruppe_KeineGruppen()
    {
        var auslosung = KoRundeNachGruppenphasen(Eintrag(Team(1)), Eintrag(Team(2)));
        auslosung.Regeln.Clear();
        AbgeschlosseneGruppenauslosung(11, 2, (1, 1));

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.GruppeJeMannschaft.Should().BeEmpty();
        vorbereitung.Regeln.KeineGleicheGruppe.Should().BeFalse();
    }

    // Platzhalter tragen ihre Gruppe im Namen — dann braucht es die Gruppenauslosung nicht.
    [Fact]
    public async Task Vorbereiten_NurPlatzhalterMitGruppeImNamen_LaedtKeineGruppen()
    {
        var auslosung = KoRundeNachGruppenphasen(
            new LostopfEintrag { PlatzhalterName = "1. Gruppe A" }, new LostopfEintrag { PlatzhalterName = "2. Gruppe B" });
        auslosung.Lostoepfe.Single(l => l.Reihenfolge == 2).Eintraege =
            [new LostopfEintrag { PlatzhalterName = "Sieger Gruppe C" }, new LostopfEintrag { PlatzhalterName = "2. Gruppe D" }];
        AbgeschlosseneGruppenauslosung(11, 2, (1, 1), (2, 2));

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.GruppeJeMannschaft.Should().BeEmpty();
    }

    [Fact]
    public async Task Vorbereiten_PlatzhalterOhneGruppeImNamen_LaedtGruppen()
    {
        var auslosung = KoRundeNachGruppenphasen(
            new LostopfEintrag { PlatzhalterName = "1. bester 3. Platz" }, new LostopfEintrag { PlatzhalterName = "2. bester 3. Platz" });
        AbgeschlosseneGruppenauslosung(11, 2, (2, 7));

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.GruppeJeMannschaft.Should().BeEquivalentTo(new Dictionary<int, string> { [7] = "B" });
    }

    // ── Gruppenköpfe ────────────────────────────────────────────────────────────────────────────────────

    private Auslosung Gruppenphase(int teamsInTopf1, params int[] gastgeberGruppen)
    {
        var auslosung = NeueAuslosung(
            Rundenart.Gruppenphase, Auslosungsart.NachToepfen,
            [TopfMitTeams(1, 1, teamsInTopf1), TopfMitTeams(2, 20, 2), TopfMitTeams(3, 30, 2)], gruppenAnzahl: 2);
        auslosung.TurnierRunde.GastgeberGruppen = [.. gastgeberGruppen];
        auslosung.TurnierRunde.EingangsMannschaftsanzahl = 6;
        auslosung.TurnierRunde.Reihenfolge = 1;
        auslosung.TurnierRunde.TurnierInstanzId = 42;
        _runden.Speichern(auslosung.TurnierRunde);
        _repo.Speichern(auslosung);
        return auslosung;
    }

    [Fact]
    public async Task Vorbereiten_GastgeberKommtNeuInTopf1_AuslosungWirdGespeichert()
    {
        var auslosung = Gruppenphase(teamsInTopf1: 1, 2);
        _repo.Kandidaten = new GruppenkopfKandidaten([99], [], new Dictionary<int, string> { [99] = "Gastgeber" });

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.Gruppenkoepfe.Should().BeEquivalentTo(new Dictionary<int, int> { [99] = 1 });
        auslosung.Lostoepfe.Single(l => l.Reihenfolge == 1).Eintraege.Select(e => e.MannschaftId).Should().Contain(99);
        _repo.Aktualisierungen.Should().Be(1);
    }

    [Fact]
    public async Task Vorbereiten_GastgeberLiegtSchonInTopf1_NichtsZuSpeichern()
    {
        var auslosung = Gruppenphase(teamsInTopf1: 2, 2);
        _repo.Kandidaten = new GruppenkopfKandidaten([1], [], new Dictionary<int, string> { [1] = "Team 1" });

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.Gruppenkoepfe.Should().BeEquivalentTo(new Dictionary<int, int> { [1] = 1 });
        _repo.Aktualisierungen.Should().Be(0);
    }

    [Fact]
    public async Task Vorbereiten_NurTitelverteidigerMitGruppe_WirdAlsKopfEingelegt()
    {
        var auslosung = Gruppenphase(teamsInTopf1: 1);
        auslosung.TurnierRunde.TitelverteidigerGruppe = 2;
        _repo.Kandidaten = new GruppenkopfKandidaten([], [88], new Dictionary<int, string> { [88] = "Titelträger" });

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.Gruppenkoepfe.Should().BeEquivalentTo(new Dictionary<int, int> { [88] = 1 });
        _repo.Aktualisierungen.Should().Be(1);
    }

    [Fact]
    public async Task Vorbereiten_KeineKoepfeVorgegeben_KeineAbfrageUndNichtsGespeichert()
    {
        var auslosung = Gruppenphase(teamsInTopf1: 2);
        _repo.Kandidaten = new GruppenkopfKandidaten([99], [88], new Dictionary<int, string>());

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.Gruppenkoepfe.Should().BeEmpty();
        _repo.Aktualisierungen.Should().Be(0);
    }

    [Fact]
    public async Task Vorbereiten_ZweiKoepfeOhnePlatz_MeldungNenntBeideNamen()
    {
        var auslosung = Gruppenphase(teamsInTopf1: 2, 1, 2);
        auslosung.Lostoepfe.Single(l => l.Reihenfolge == 2).Eintraege.Add(Eintrag(Team(21)));
        auslosung.Lostoepfe.Single(l => l.Reihenfolge == 3).Eintraege.Add(Eintrag(Team(31)));
        _repo.Kandidaten = new GruppenkopfKandidaten(
            [97, 98], [], new Dictionary<int, string> { [97] = "Dänemark" });

        var vorbereiten = () => Vorbereitung().VorbereitenAsync(auslosung, default);

        await vorbereiten.Should().ThrowAsync<InvalidOperationException>().WithMessage(
            "Dänemark, Mannschaft 98 führen als Gastgeber bzw. Titelverteidiger je eine Gruppe fest an und gehören in die " +
            "Lostöpfe, die sind aber schon voll. Bitte ein Team herausnehmen – der Gruppenkopf kommt dann beim Auslosen " +
            "von selbst in Topf 1.");
        _repo.Aktualisierungen.Should().Be(0);
    }

    [Fact]
    public async Task Vorbereiten_EinKopfOhnePlatz_MeldungImEinzahl()
    {
        var auslosung = Gruppenphase(teamsInTopf1: 2, 1);
        auslosung.Lostoepfe.Single(l => l.Reihenfolge == 3).Eintraege.Add(Eintrag(Team(31)));
        auslosung.TurnierRunde.EingangsMannschaftsanzahl = 6;
        auslosung.Lostoepfe.Single(l => l.Reihenfolge == 2).Eintraege.Add(Eintrag(Team(21)));
        _repo.Kandidaten = new GruppenkopfKandidaten([97], [], new Dictionary<int, string> { [97] = "Dänemark" });

        var vorbereiten = () => Vorbereitung().VorbereitenAsync(auslosung, default);

        await vorbereiten.Should().ThrowAsync<InvalidOperationException>().WithMessage(
            "Dänemark führt als Gastgeber bzw. Titelverteidiger eine Gruppe fest an und gehört in die Lostöpfe, die sind " +
            "aber schon voll. Bitte ein Team herausnehmen – der Gruppenkopf kommt dann beim Auslosen von selbst in Topf 1.");
    }

    // ── Regelkontext ────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Vorbereiten_MitRueckspiel_WandertInDenRegelkontext()
    {
        var auslosung = KoRundeNachGruppenphasen(Eintrag(Team(1)), Eintrag(Team(2)));
        auslosung.TurnierRunde.MitRueckspiel = true;

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.Regeln.MitRueckspiel.Should().BeTrue();
    }

    private Auslosung MitUnterklassigenRegel()
    {
        var auslosung = KoRundeNachGruppenphasen(Eintrag(Team(1)), Eintrag(Team(2)));
        auslosung.Regeln.Clear();
        auslosung.Regeln.Add(new AuslosungsRegel
        {
            AuslosungId = auslosung.Id, Regelart = AuslosungsRegelArt.HeimrechtFuerUnterklassige, Beschreibung = "x", IstAktiv = true
        });
        return auslosung;
    }

    [Fact]
    public async Task Vorbereiten_UnterklassigeOhneStandardRangliste_KeineSpielklassen()
    {
        var auslosung = MitUnterklassigenRegel();

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.Regeln.HeimrechtFuerUnterklassige.Should().BeSameAs(Spielklassen.Keine);
    }

    [Fact]
    public async Task Vorbereiten_UnterklassigeMitStandardRangliste_SpielklassenAusDerRangliste()
    {
        var auslosung = MitUnterklassigenRegel();
        auslosung.TurnierRunde.StandardRanglisteId = 5;
        _ranglisten.Speichern(new Rangliste { Id = 5, ProfigrenzeSpielklasse = 2 });

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.Regeln.HeimrechtFuerUnterklassige.Should().NotBeNull().And.NotBeSameAs(Spielklassen.Keine);
        vorbereitung.Regeln.HeimrechtFuerUnterklassige.Profigrenze.Should().Be(2);
    }

    [Fact]
    public async Task Vorbereiten_UnterklassigeStandardRanglisteFehlt_KeineSpielklassen()
    {
        var auslosung = MitUnterklassigenRegel();
        auslosung.TurnierRunde.StandardRanglisteId = 404;

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.Regeln.HeimrechtFuerUnterklassige.Should().BeSameAs(Spielklassen.Keine);
    }

    [Fact]
    public async Task Vorbereiten_RegelUnterklassigeNichtAngehakt_KeineSpielklassenGeladen()
    {
        var auslosung = MitUnterklassigenRegel();
        auslosung.Regeln.Clear();
        auslosung.TurnierRunde.StandardRanglisteId = 5;
        _ranglisten.Speichern(new Rangliste { Id = 5 });

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.Regeln.HeimrechtFuerUnterklassige.Should().BeNull();
    }

    [Fact]
    public async Task Vorbereiten_RundeNichtInDerInstanz_KeineGruppen()
    {
        var auslosung = KoRundeNachGruppenphasen(Eintrag(Team(1)), Eintrag(Team(2)));
        auslosung.TurnierRunde.TurnierInstanzId = 99;
        AbgeschlosseneGruppenauslosung(11, 2, (1, 1));

        var vorbereitung = await Vorbereitung().VorbereitenAsync(auslosung, default);

        vorbereitung.GruppeJeMannschaft.Should().BeEmpty();
    }
}
