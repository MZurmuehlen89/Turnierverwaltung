using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

public class AuslosungAnzeigeTexteTests
{
    [Fact]
    public void RegelnGesperrtHinweis_Abgeschlossen_NenntZuruecksetzen()
        => AuslosungAnzeigeTexte.RegelnGesperrtHinweis(AuslosungsStatus.Abgeschlossen)
            .Should().Be("Auslosung ist abgeschlossen – zum Ändern zurücksetzen");

    [Fact]
    public void RegelnGesperrtHinweis_Abgebrochen_NenntNichtMehrAenderbar()
        => AuslosungAnzeigeTexte.RegelnGesperrtHinweis(AuslosungsStatus.Abgebrochen)
            .Should().Be("Auslosung ist abgebrochen – Regeln sind nicht mehr änderbar");

    [Theory]
    [InlineData(AuslosungsStatus.Vorbereitung)]
    [InlineData(AuslosungsStatus.Laufend)]
    public void RegelnGesperrtHinweis_AenderbarerStatus_KeinHinweis(AuslosungsStatus status)
        => AuslosungAnzeigeTexte.RegelnGesperrtHinweis(status).Should().BeNull();

    // ── Anzeigenamen und Hinweise (#618) ───────────────────────────────────────
    // Die langen Erklärtexte werden nicht wörtlich festgehalten (Rauschen bei jeder Umformulierung); geprüft ist, dass
    // jede Art und jede angebotene Regel einen Text hat und keiner auf den Standardzweig („“) fällt.

    [Theory]
    [InlineData(Auslosungsart.Zufall, "Zufällig")]
    [InlineData(Auslosungsart.NachSetzliste, "Nach Setzliste")]
    [InlineData(Auslosungsart.NachToepfen, "Nach Töpfen")]
    [InlineData(Auslosungsart.TopfZuordnung, "Topf-Zuordnung (UCL)")]
    [InlineData(Auslosungsart.GruppensiegerGegenGruppenzweite, "Gruppensieger vs. Zweite")]
    [InlineData(Auslosungsart.Manuell, "Manuell")]
    public void AuslosungsartAnzeigeName_Wortlaut(Auslosungsart art, string erwartet)
        => AuslosungAnzeigeTexte.AuslosungsartAnzeigeName(art).Should().Be(erwartet);

    [Theory]
    [InlineData(AuslosungsStatus.Vorbereitung, "Vorbereitung")]
    [InlineData(AuslosungsStatus.Laufend, "Laufend")]
    [InlineData(AuslosungsStatus.Abgeschlossen, "Abgeschlossen")]
    [InlineData(AuslosungsStatus.Abgebrochen, "Abgebrochen")]
    public void StatusAnzeigeName_Wortlaut(AuslosungsStatus status, string erwartet)
        => AuslosungAnzeigeTexte.StatusAnzeigeName(status).Should().Be(erwartet);

    [Fact]
    public void AuslosungsartHinweisText_JedeArtHatEinenText()
        => Enum.GetValues<Auslosungsart>().Should().AllSatisfy(
            art => AuslosungAnzeigeTexte.AuslosungsartHinweisText(art).Should().NotBeNullOrWhiteSpace($"für {art}"));

    [Fact]
    public void RegelBeschreibung_JedeAngeboteneRegelHatEinenText()
        => AuslosungsRegelKompatibilitaet.AngeboteneRegeln.Should().AllSatisfy(
            regel => AuslosungAnzeigeTexte.RegelBeschreibung(regel).Should().NotBeNullOrWhiteSpace($"für {regel}"));

    [Fact]
    public void AuslosungsartOptionen_NennenAnzeigenamenInDerReihenfolgeDerKompatiblenArten()
    {
        var optionen = AuslosungAnzeigeTexte.AuslosungsartOptionen(Rundenart.TopfLiga);

        optionen.Should().ContainSingle().Which.Should().Match<AuslosungsartOption>(
            o => o.Wert == Auslosungsart.TopfZuordnung && o.Anzeige == "Topf-Zuordnung (UCL)");
    }

    [Theory]
    [InlineData(Auslosungsart.NachSetzliste, Rundenart.SchweizerSystem,
        "⚠  Im Schweizer System wird die Paarung automatisch anhand der Tabelle berechnet. " +
        "Eine manuelle Setzlisten-Auslosung ist hier in der Regel nicht sinnvoll.")]
    [InlineData(Auslosungsart.NachToepfen, Rundenart.Liga,
        "⚠  Liga besteht aus nur einer Gruppe — die Topf-/Setzlisten-Reihenfolge hat hier " +
        "keine Auswirkung, alle Teams landen unabhängig davon in derselben Gruppe.")]
    [InlineData(Auslosungsart.NachSetzliste, Rundenart.Liga,
        "⚠  Liga besteht aus nur einer Gruppe — die Topf-/Setzlisten-Reihenfolge hat hier " +
        "keine Auswirkung, alle Teams landen unabhängig davon in derselben Gruppe.")]
    public void AuslosungsartWarnungText_Wortlaut(Auslosungsart art, Rundenart rundenart, string erwartet)
        => AuslosungAnzeigeTexte.AuslosungsartWarnungText(art, rundenart).Should().Be(erwartet);

    [Fact]
    public void AuslosungsartWarnungText_UnkritischeKombination_Keine()
        => AuslosungAnzeigeTexte.AuslosungsartWarnungText(Auslosungsart.Zufall, Rundenart.KoRunde).Should().BeNull();
}
