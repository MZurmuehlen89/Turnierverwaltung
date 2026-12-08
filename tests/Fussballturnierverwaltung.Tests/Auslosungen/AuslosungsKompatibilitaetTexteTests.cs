using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Die Texte und Randfälle der Kompatibilitäts-Matrizen (#618): Anzeigenamen, Sperrgründe und Hinweise, die
/// die Oberfläche dem Anwender zeigt, stehen hier wörtlich fest — ein Tippfehler oder ein leerer Text fiele sonst nicht
/// auf —, dazu die Grenzen der Topf-Anzahl und die Logik von <c>AlsVorgabeMoeglich</c>.</summary>
public class AuslosungsKompatibilitaetTexteTests
{
    // ── AuslosungsKompatibilitaet ───────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(Auslosungsart.GruppensiegerGegenGruppenzweite, Rundenart.Gruppenphase,
        "Auslosungsart 'Gruppensieger vs. Zweite' ist nur für K.O.-Runden geeignet, die auf eine Gruppenphase folgen.")]
    [InlineData(Auslosungsart.TopfZuordnung, Rundenart.KoRunde,
        "Auslosungsart 'Topf-Zuordnung' weist Teams direkt Gruppenplätzen zu und ist für K.O.-Runden nicht geeignet. " +
        "Verwenden Sie stattdessen 'Zufällig' oder 'Nach Töpfen'.")]
    [InlineData(Auslosungsart.TopfZuordnung, Rundenart.SchweizerSystem,
        "Auslosungsart 'Topf-Zuordnung' lost alle Gegner im Voraus — im Schweizer System ergeben sie sich je Spieltag " +
        "aus der Tabelle. Verwenden Sie 'Zufällig', 'Nach Töpfen' oder 'Nach Setzliste'.")]
    [InlineData(Auslosungsart.TopfZuordnung, Rundenart.Gruppenphase,
        "Auslosungsart 'Topf-Zuordnung' ist für die Ligaphase der UEFA-Klubwettbewerbe gedacht, nicht für eine " +
        "klassische Gruppenphase. Verwenden Sie 'Nach Töpfen' für eine topfbasierte Gruppenauslosung.")]
    [InlineData(Auslosungsart.Manuell, Rundenart.TopfLiga,
        "Eine TopfLiga (Ligaphase) lässt sich nicht von Hand ziehen — jedes Team braucht Gegner aus allen Töpfen. " +
        "Verwenden Sie 'Topf-Zuordnung'.")]
    [InlineData(Auslosungsart.Zufall, Rundenart.TopfLiga,
        "Eine TopfLiga (Ligaphase) wird ausschließlich per 'Topf-Zuordnung' ausgelost — nur so erhält jedes Team " +
        "Gegner aus allen Töpfen.")]
    public void InkompatibilitaetsGrund_WortlautJeZweig(Auslosungsart art, Rundenart rundenart, string erwartet) =>
        AuslosungsKompatibilitaet.InkompatibilitaetsGrund(rundenart, art).Should().Be(erwartet);

    // ── AuslosungsRegelKompatibilitaet ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(AuslosungsRegelArt.KeinGleichesLand, "Kein gleiches Land")]
    [InlineData(AuslosungsRegelArt.KeineGleicheGruppe, "Keine gleiche Gruppe")]
    [InlineData(AuslosungsRegelArt.HeimrechtNachLos, "Heimrecht nach Los")]
    [InlineData(AuslosungsRegelArt.HeimrechtNachSetzliste, "Heimrecht nach Setzliste")]
    [InlineData(AuslosungsRegelArt.HeimrechtFuerUnterklassige, "Heimrecht für Unterklassige")]
    [InlineData(AuslosungsRegelArt.HeimrechtFuerUnterenTopf, "Heimrecht für den unteren Topf")]
    [InlineData(AuslosungsRegelArt.FreilosMoeglich, "Freilos möglich")]
    [InlineData(AuslosungsRegelArt.Konfoederationsverteilung, "Konföderationsverteilung")]
    public void RegelAnzeigeName_Wortlaut(AuslosungsRegelArt regel, string erwartet) =>
        AuslosungsRegelKompatibilitaet.AnzeigeName(regel).Should().Be(erwartet);

    [Fact]
    public void SperrGrund_UnterenTopfOhneMehrereToepfe_Wortlaut() =>
        AuslosungsRegelKompatibilitaet.SperrGrund(
                AuslosungsRegelArt.HeimrechtFuerUnterenTopf, Auslosungsart.Zufall, Rundenart.KoRunde, folgtAufGruppenphase: true)
            .Should().Be("Diese Auslosungsart kennt nur einen Lostopf — es gibt keinen unteren Topf, dem das Heimrecht " +
                         "zufallen könnte.");

    // Die Rundenart sperrt vor der Regel: Ohne diese Vorrangregel wäre „Kein gleiches Land“ in einer Liga wählbar.
    [Fact]
    public void SperrGrund_RundenartLiga_GehtDerRegelVor() =>
        AuslosungsRegelKompatibilitaet.SperrGrund(
                AuslosungsRegelArt.KeinGleichesLand, Auslosungsart.Zufall, Rundenart.Liga, folgtAufGruppenphase: true)
            .Should().Be("In einer Liga spielt jeder gegen jeden — es gibt weder Gruppen noch ausgeloste Paarungen, auf " +
                         "die diese Regel wirken könnte.");

    [Fact]
    public void ImmerAktivGrund_SchweizerSystemFreilos_Wortlaut() =>
        AuslosungsRegelKompatibilitaet.ImmerAktivGrund(
                AuslosungsRegelArt.FreilosMoeglich, Auslosungsart.Zufall, Rundenart.SchweizerSystem)
            .Should().Be("Beim Schweizer System immer aktiv — bei ungerader Teamzahl setzt je Spieltag ein Team aus.");

    [Fact]
    public void ImmerAktivGrund_GruppensiegerGegenZweite_Wortlaut() =>
        AuslosungsRegelKompatibilitaet.ImmerAktivGrund(
                AuslosungsRegelArt.KeineGleicheGruppe, Auslosungsart.GruppensiegerGegenGruppenzweite, Rundenart.KoRunde)
            .Should().Be("Bei 'Gruppensieger vs. Zweite' immer aktiv — ein Gruppensieger trifft nie auf den Zweiten der " +
                         "eigenen Gruppe.");

    // Nur die Heimrecht-Regeln untereinander schließen sich aus — weder eine Regel mit sich selbst noch eine
    // andere Regel mit einer Heimrecht-Regel.
    [Theory]
    [InlineData(AuslosungsRegelArt.HeimrechtNachLos, AuslosungsRegelArt.HeimrechtNachLos)]
    [InlineData(AuslosungsRegelArt.KeinGleichesLand, AuslosungsRegelArt.HeimrechtNachLos)]
    [InlineData(AuslosungsRegelArt.HeimrechtNachSetzliste, AuslosungsRegelArt.KeinGleichesLand)]
    public void SchliessenSichAus_NichtMitSichSelbstUndNichtOhneZweiteHeimrechtRegel(AuslosungsRegelArt a, AuslosungsRegelArt b) =>
        AuslosungsRegelKompatibilitaet.SchliessenSichAus(a, b).Should().BeFalse();

    // „Freilos möglich“ ist in einer Ligaphase nie vorgebbar: die Topf-Zuordnung kennt kein Freilos, jede andere Art
    // ist für sie gar nicht wählbar und darf nicht mitzählen.
    [Fact]
    public void AlsVorgabeMoeglich_TopfLigaFreilos_Nein() =>
        AuslosungsRegelKompatibilitaet.AlsVorgabeMoeglich(
                AuslosungsRegelArt.FreilosMoeglich, Rundenart.TopfLiga, vorgegebeneArt: null, folgtAufGruppenphase: false,
                paarungFestVorgegeben: false)
            .Should().BeFalse();

    // Genügt eine zur Rundenart passende Art, ist die Regel vorgebbar — auch wenn andere Arten sie sperren (Zufall hat
    // keinen unteren Topf).
    [Fact]
    public void AlsVorgabeMoeglich_NurEineArtLaesstDieRegelWirken_Ja() =>
        AuslosungsRegelKompatibilitaet.AlsVorgabeMoeglich(
                AuslosungsRegelArt.HeimrechtFuerUnterenTopf, Rundenart.KoRunde, vorgegebeneArt: null, folgtAufGruppenphase: false,
                paarungFestVorgegeben: false)
            .Should().BeTrue();

    // ── GruppenpositionKompatibilitaet ──────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(Gruppenposition.NachTopf, "Nach Topf (Topf 1 → Position 1, Topf 2 → Position 2 …)")]
    [InlineData(Gruppenposition.Topf1Fest, "Topf 1 fest, übrige Positionen gelost")]
    [InlineData(Gruppenposition.AlleGelost, "Alle Positionen gelost")]
    public void GruppenpositionAnzeigeName_Wortlaut(Gruppenposition variante, string erwartet) =>
        GruppenpositionKompatibilitaet.AnzeigeName(variante).Should().Be(erwartet);

    [Fact]
    public void GruppenpositionSperrGrund_KeineGruppenphase_Wortlaut() =>
        GruppenpositionKompatibilitaet.SperrGrund(Rundenart.KoRunde, Auslosungsart.NachToepfen)
            .Should().Be("Die Position in der Gruppe gibt es nur in der Gruppenphase — in dieser Runde werden keine " +
                         "Gruppen ausgelost.");

    // ── AuslosungsartVorgabe: Grenzen der Topf-Anzahl ───────────────────────────────────────────────────

    [Fact]
    public void LostoepfeNachWechsel_ZweiGewaehlteToepfe_BleibenStehen() =>
        AuslosungsartVorgabe.LostoepfeNachWechsel(Auslosungsart.TopfZuordnung, bisher: 2, runde: null).Should().Be(2);

    [Theory]
    [InlineData(6, 3, 2)]    // genau zwei Teams je Gruppe: noch ein Topf je Gruppenplatz
    [InlineData(2, 3, 1)]    // weniger als zwei Teams je Gruppe: bleibt beim Bisherigen
    public void LostoepfeNachWechsel_GruppenphaseGrenzeZweiTeamsJeGruppe(int teams, int gruppen, int erwartet)
    {
        var runde = new TurnierRunde { Rundenart = Rundenart.Gruppenphase, EingangsMannschaftsanzahl = teams, GruppenAnzahl = gruppen };

        AuslosungsartVorgabe.LostoepfeNachWechsel(Auslosungsart.NachToepfen, bisher: 1, runde).Should().Be(erwartet);
    }

    [Fact]
    public void LostoepfeNachWechsel_NullGruppen_BleibtBeimBisherigenStattZuTeilen()
    {
        var runde = new TurnierRunde { Rundenart = Rundenart.Gruppenphase, EingangsMannschaftsanzahl = 16, GruppenAnzahl = 0 };

        AuslosungsartVorgabe.LostoepfeNachWechsel(Auslosungsart.NachToepfen, bisher: 1, runde).Should().Be(1);
    }
}
