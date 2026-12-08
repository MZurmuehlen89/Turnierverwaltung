using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.Tests.Auslosungen.AuslosungTestdaten;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Gastgeber und Titelverteidiger als feste Gruppenköpfe (Issue #487).</summary>
public class GruppenkoepfeTests
{
    private const int STARTWERTE = 40;

    private static TurnierRunde Gruppenphase(int[] gastgeberGruppen, int? titelverteidigerGruppe = null, bool tvInTopf1 = false) =>
        new()
        {
            Rundenart = Rundenart.Gruppenphase, GruppenAnzahl = 3, GastgeberGruppen = [.. gastgeberGruppen],
            TitelverteidigerGruppe = titelverteidigerGruppe,
            Topfregel = tvInTopf1 ? Topfregel.TitelverteidigerUndRangliste : Topfregel.NachRangliste
        };

    // ── Bestimmen und Topf 1 ──────────────────────────────────────────────────

    [Fact]
    public void Bestimmen_GastgeberInReihenfolgeDerListe_UeberzaehligeOhneGruppe()
    {
        var koepfe = Gruppenkoepfe.Bestimmen(Gruppenphase([1, 2, 4]), [10, 11, 12, 13], titelverteidigerIds: []);

        koepfe.Should().BeEquivalentTo(new Dictionary<int, int> { [10] = 0, [11] = 1, [12] = 3 });
    }

    [Fact]
    public void Bestimmen_TitelverteidigerIstGastgeber_GastgeberGruppeZaehlt()
    {
        var koepfe = Gruppenkoepfe.Bestimmen(Gruppenphase([1], titelverteidigerGruppe: 3), [10], titelverteidigerIds: [10]);

        koepfe.Should().BeEquivalentTo(new Dictionary<int, int> { [10] = 0 });
    }

    [Fact]
    public void Bestimmen_KeineGruppenphase_KeineKoepfe()
    {
        var runde = Gruppenphase([1], 2);
        runde.Rundenart = Rundenart.KoRunde;

        Gruppenkoepfe.Bestimmen(runde, [10], [20]).Should().BeEmpty();
    }

    [Fact]
    public void VorabInTopf1_GruppenkoepfeKommenInTopf1() =>
        Topf1Vorgabe.Bestimmen(Gruppenphase([1], 2), [10], [20], []).Should().Equal(10, 20);

    [Fact]
    public void VorabInTopf1_TitelverteidigerOhneGruppe_NurMitHaken()
    {
        Topf1Vorgabe.Bestimmen(Gruppenphase([1]), [10], [20], []).Should().Equal(10);
        Topf1Vorgabe.Bestimmen(Gruppenphase([1], tvInTopf1: true), [10], [20], []).Should().Equal(10, 20);
    }

    [Fact]
    public void Bestimmen_MehrereTitelverteidiger_NurDerErsteBekommtDieGruppe()
    {
        // #577 K10: bei mehreren Titelverteidigern (CL alt: Sieger CL + EL) gilt die feste Gruppe für den ersten.
        var koepfe = Gruppenkoepfe.Bestimmen(Gruppenphase([1], titelverteidigerGruppe: 3), [10], [20, 21]);

        koepfe.Should().BeEquivalentTo(new Dictionary<int, int> { [10] = 0, [20] = 2 });
    }

    // ── Einlegen ──────────────────────────────────────────────────────────────

    private static readonly Dictionary<int, int> _gastgeber10 = new() { [10] = 1 };

    [Fact]
    public void Einlegen_FehlenderKopfKommtInDenErstenTopf()
    {
        var toepfe = new[] { TopfMitTeams(2, ersteId: 4, anzahl: 2), TopfMitTeams(1, ersteId: 1, anzahl: 2) };

        var (geaendert, ohnePlatz) = Gruppenkoepfe.Einlegen(_gastgeber10, toepfe, hoechstens: 6);

        geaendert.Should().BeTrue();
        ohnePlatz.Should().BeEmpty();
        toepfe[1].Eintraege.Select(e => e.MannschaftId).Should().Equal(1, 2, 10);
    }

    [Fact]
    public void Einlegen_KopfLiegtSchonInEinemTopf_AendertNichts()
    {
        var toepfe = new[] { TopfMitTeams(1, ersteId: 1, anzahl: 2), TopfMitTeams(2, ersteId: 9, anzahl: 2) };

        Gruppenkoepfe.Einlegen(_gastgeber10, toepfe, hoechstens: 6).Geaendert.Should().BeFalse();
        toepfe[0].Eintraege.Should().HaveCount(2);
    }

    [Fact]
    public void Einlegen_ToepfeVoll_KopfOhnePlatz()
    {
        var toepfe = new[] { TopfMitTeams(1, ersteId: 1, anzahl: 3) };

        var (geaendert, ohnePlatz) = Gruppenkoepfe.Einlegen(_gastgeber10, toepfe, hoechstens: 3);

        geaendert.Should().BeFalse();
        ohnePlatz.Should().Equal(10);
        toepfe[0].Eintraege.Should().HaveCount(3);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public void Einlegen_OhneGrenze_AlleFehlendenKommenInTopf1(int? hoechstens)
    {
        var toepfe = new[] { TopfMitTeams(1, ersteId: 1, anzahl: 5) };
        var koepfe = new Dictionary<int, int> { [10] = 0, [11] = 1 };

        var (geaendert, ohnePlatz) = Gruppenkoepfe.Einlegen(koepfe, toepfe, hoechstens);

        geaendert.Should().BeTrue();
        ohnePlatz.Should().BeEmpty();
        toepfe[0].Eintraege.Select(e => e.MannschaftId).Should().Equal(1, 2, 3, 4, 5, 10, 11);
    }

    // Platz für einen von zwei fehlenden Köpfen: der erste kommt hinein, der zweite bleibt ohne Platz.
    [Fact]
    public void Einlegen_NurEinPlatzFrei_ErsterKommtHineinZweiterOhnePlatz()
    {
        var toepfe = new[] { TopfMitTeams(1, ersteId: 1, anzahl: 4) };
        var koepfe = new Dictionary<int, int> { [10] = 0, [11] = 1 };

        var (geaendert, ohnePlatz) = Gruppenkoepfe.Einlegen(koepfe, toepfe, hoechstens: 5);

        geaendert.Should().BeTrue();
        ohnePlatz.Should().Equal(11);
        toepfe[0].Eintraege.Select(e => e.MannschaftId).Should().Equal(1, 2, 3, 4, 10);
    }

    [Fact]
    public void Einlegen_ZaehltTeamsAllerToepfeGegenDieGrenze()
    {
        var toepfe = new[] { TopfMitTeams(1, ersteId: 1, anzahl: 2), TopfMitTeams(2, ersteId: 5, anzahl: 3) };

        var (geaendert, ohnePlatz) = Gruppenkoepfe.Einlegen(_gastgeber10, toepfe, hoechstens: 5);

        geaendert.Should().BeFalse();
        ohnePlatz.Should().Equal(10);
    }

    [Fact]
    public void Einlegen_GrenzeUeberschritten_KeinNegativerPlatz()
    {
        var toepfe = new[] { TopfMitTeams(1, ersteId: 1, anzahl: 4) };

        var (geaendert, ohnePlatz) = Gruppenkoepfe.Einlegen(_gastgeber10, toepfe, hoechstens: 2);

        geaendert.Should().BeFalse();
        ohnePlatz.Should().Equal(10);
    }

    [Fact]
    public void Einlegen_OhneToepfe_AlleKoepfeOhnePlatz()
    {
        var koepfe = new Dictionary<int, int> { [10] = 0, [11] = 1 };

        var (geaendert, ohnePlatz) = Gruppenkoepfe.Einlegen(koepfe, [], hoechstens: 6);

        geaendert.Should().BeFalse();
        ohnePlatz.Should().Equal(10, 11);
    }

    [Fact]
    public void Einlegen_EintragKenntSeinenTopf()
    {
        var toepfe = new[] { TopfMitTeams(1, ersteId: 1, anzahl: 1) };

        Gruppenkoepfe.Einlegen(_gastgeber10, toepfe, hoechstens: 6);

        toepfe[0].Eintraege.Last().Should().Match<LostopfEintrag>(e => e.LostopfId == toepfe[0].Id && e.MannschaftId == 10);
    }

    // ── Text ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("A, B, D", new[] { 1, 2, 4 })]
    [InlineData("abd", new[] { 1, 2, 4 })]
    [InlineData(" ", new int[0])]
    public void AusText_LiestBuchstaben(string text, int[] erwartet) =>
        Gruppenkoepfe.AusText(text, gruppenAnzahl: 12, out _).Should().Equal(erwartet);

    [Theory]
    [InlineData("A, 1", "*keine Gruppe*")]
    [InlineData("A, A", "*doppelt*")]
    [InlineData("E", "*4 Gruppen nicht*")]
    public void AusText_Fehler(string text, string fehler)
    {
        Gruppenkoepfe.AusText(text, gruppenAnzahl: 4, out var meldung).Should().BeNull();
        meldung.Should().Match(fehler);
    }

    // ── Nummern (#710) ────────────────────────────────────────────────────────

    [Theory]
    [InlineData("1, 2, 4", new[] { 1, 2, 4 })]
    [InlineData("1;2 4", new[] { 1, 2, 4 })]
    [InlineData("12", new[] { 12 })]
    [InlineData(" ", new int[0])]
    public void AusText_LiestZahlenBeiNummern(string text, int[] erwartet) =>
        Gruppenkoepfe.AusText(text, 12, out _, Gruppenbezeichnung.Nummern).Should().Equal(erwartet);

    [Theory]
    [InlineData("A", "*als Zahlen*")]
    [InlineData("1, 1", "*Gruppe 1 ist doppelt*")]
    [InlineData("5", "*Gruppe 5 gibt es bei 4*")]
    public void AusText_FehlerBeiNummern(string text, string fehler)
    {
        Gruppenkoepfe.AusText(text, 4, out var meldung, Gruppenbezeichnung.Nummern).Should().BeNull();
        meldung.Should().Match(fehler);
    }

    [Fact]
    public void AusText_ZahlBeiBuchstaben_NenntDieBuchstaben()
    {
        Gruppenkoepfe.AusText("1", 4, out var meldung).Should().BeNull();
        meldung.Should().Match("*als Buchstaben*");
    }

    [Fact]
    public void AlsText_Nummern() => Gruppenkoepfe.AlsText([1, 2, 4], Gruppenbezeichnung.Nummern).Should().Be("1, 2, 4");

    [Fact]
    public void Widerspruch_NenntDieGruppeAlsNummer() =>
        Gruppenkoepfe.Widerspruch([2], 2, 4, Gruppenbezeichnung.Nummern).Should().Match("*Gruppe 2*zugleich*");

    [Fact]
    public void AlsText_Buchstaben() => Gruppenkoepfe.AlsText([1, 2, 4]).Should().Be("A, B, D");

    [Fact]
    public void Widerspruch_GleicheGruppeFuerGastgeberUndTitelverteidiger() =>
        Gruppenkoepfe.Widerspruch([1], 1, 4).Should().Match("*Gruppe A*zugleich*");

    // ── Auslosen ──────────────────────────────────────────────────────────────

    // Drei Gruppen, Topf 1 = 1–3, Topf 2 = 4–6, Topf 3 = 7–9; Gastgeber ist Team 3, Titelverteidiger Team 5 (Topf 2).
    private static readonly Dictionary<int, int> _gastgeberBTitelverteidigerC = new() { [3] = 1, [5] = 2 };

    private static readonly RegelKontext _ohneRegeln = new(false, false, false, false, false, false, false);

    private static List<List<AuslosungsErgebnis>> AlleZiehungen(Auslosungsart art, Dictionary<int, int> koepfe)
    {
        var auslosung = NeueAuslosung(Rundenart.Gruppenphase, art,
            [TopfMitTeams(1, ersteId: 1, anzahl: 3), TopfMitTeams(2, ersteId: 4, anzahl: 3), TopfMitTeams(3, ersteId: 7, anzahl: 3)],
            gruppenAnzahl: 3);
        auslosung.Gruppenposition = Gruppenposition.AlleGelost;
        return [.. Enumerable.Range(1, STARTWERTE).Select(s =>
            Losverfahren.Ausloesen(auslosung, new LosVorbereitung(_ohneRegeln, new Dictionary<int, string>(), koepfe), new Random(s)))];
    }

    private static List<int> Gruppe(List<AuslosungsErgebnis> ziehung, int nummer) =>
        [.. ziehung.Where(e => e.PaarungsNummer == nummer).Select(e => e.HeimMannschaftId!.Value)];

    [Theory]
    [InlineData(Auslosungsart.NachToepfen)]
    [InlineData(Auslosungsart.NachSetzliste)]
    public void Ausloesen_KoepfeFuehrenIhreGruppeAn_JeGruppeEinTeamJeTopf(Auslosungsart art)
    {
        AlleZiehungen(art, _gastgeberBTitelverteidigerC).Should().AllSatisfy(ziehung =>
        {
            Gruppe(ziehung, 2).First().Should().Be(3, "der Gastgeber führt Gruppe B an");
            Gruppe(ziehung, 3).First().Should().Be(5, "der Titelverteidiger führt Gruppe C an");
            foreach (int nr in new[] { 1, 2, 3 })
                Gruppe(ziehung, nr).Select(id => (id - 1) / 3).Should().BeEquivalentTo([0, 1, 2]);
        });
    }

    [Fact]
    public void Ausloesen_Zufall_KoepfeFuehrenIhreGruppeAn() =>
        AlleZiehungen(Auslosungsart.Zufall, _gastgeberBTitelverteidigerC).Should().AllSatisfy(ziehung =>
        {
            Gruppe(ziehung, 2).First().Should().Be(3);
            Gruppe(ziehung, 3).First().Should().Be(5);
            ziehung.GroupBy(e => e.PaarungsNummer).Should().OnlyContain(g => g.Count() == 3);
        });

    // Gastgeber (Team 3) auf B, die übrigen Gesetzten aus Topf 1 füllen in Topf-Reihenfolge die freien Gruppen A und C.
    [Fact]
    public void Ausloesen_NachSetzliste_GesetzteFuellenDieFreienGruppen()
    {
        var auslosung = NeueAuslosung(Rundenart.Gruppenphase, Auslosungsart.NachSetzliste,
            [Topf(1, Eintrag(Team(1)), Eintrag(Team(2)), Eintrag(Team(3))),
             TopfMitTeams(2, ersteId: 4, anzahl: 3), TopfMitTeams(3, ersteId: 7, anzahl: 3)],
            gruppenAnzahl: 3);

        foreach (int s in Enumerable.Range(1, STARTWERTE))
        {
            var ziehung = Losverfahren.Ausloesen(
                auslosung, new LosVorbereitung(_ohneRegeln, new Dictionary<int, string>(), new Dictionary<int, int> { [3] = 1 }),
                new Random(s));
            Gruppe(ziehung, 1).First().Should().Be(1);
            Gruppe(ziehung, 2).First().Should().Be(3);
            Gruppe(ziehung, 3).First().Should().Be(2);
        }
    }

    // ── Randfälle der Texteingabe und der Vorgaben (#618) ─────────────────────

    [Theory]
    [InlineData("0")]
    [InlineData("1x")]
    public void AusText_UngueltigeZahlBeiNummern_Fehler(string text)
    {
        Gruppenkoepfe.AusText(text, 4, out var fehler, Gruppenbezeichnung.Nummern).Should().BeNull();
        fehler.Should().Contain("keine Gruppe");
    }

    [Fact]
    public void AusText_LetzterBuchstabeZ_IstGruppe26() =>
        Gruppenkoepfe.AusText("Z", 26, out _).Should().Equal(26);

    [Fact]
    public void AusText_ZeichenHinterDemAlphabet_KeineGruppe()
    {
        Gruppenkoepfe.AusText("[", 40, out var fehler).Should().BeNull();
        fehler.Should().Contain("keine Gruppe");
    }

    [Fact]
    public void Widerspruch_LetzteGruppeIstErlaubt() =>
        Gruppenkoepfe.Widerspruch([3], titelverteidigerGruppe: null, gruppenAnzahl: 3).Should().BeNull();

    [Fact]
    public void Bestimmen_TitelverteidigerGruppeOhneTitelverteidiger_KeinKopf() =>
        Gruppenkoepfe.Bestimmen(Gruppenphase([], titelverteidigerGruppe: 2), [], []).Should().BeEmpty();
}
