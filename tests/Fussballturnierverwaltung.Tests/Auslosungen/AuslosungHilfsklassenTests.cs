using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Grenzwerte und Texte der kleinen Hilfsklassen der Auslosung (#618): Gruppenkennung, Konföderationsgrenzen,
/// Quotenstand, Regeltext, Pool ohne Mannschaftszahl, Raster ohne Gruppen.</summary>
public class AuslosungHilfsklassenTests
{
    // ── Gruppenbezeichnungen ────────────────────────────────────────────────────────────────────────────

    // Eine Runde hinter dem Ende der Liste (index == Count) ist keine Gruppenphase — kein Zugriff über das Ende hinaus.
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Bestimmen_IndexAusserhalbDerListe_Buchstaben(int index)
    {
        Rundenart[] arten = [Rundenart.Gruppenphase, Rundenart.Gruppenphase];

        Gruppenbezeichnungen.Bestimmen(arten, index).Should().Be(Gruppenbezeichnung.Buchstaben);
    }

    // ── GruppenHerkunft ─────────────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(1, "A")]
    [InlineData(26, "Z")]
    [InlineData(27, "G27")]
    public void Buchstabe_BisZUndDarueberMitG(int gruppe, string erwartet) =>
        GruppenHerkunft.Buchstabe(gruppe).Should().Be(erwartet);

    // ── KonfoederationsGrenzen ──────────────────────────────────────────────────────────────────────────

    [Fact]
    public void KonfoederationsGrenzen_NullGruppen_Fehler()
    {
        var bauen = () => new KonfoederationsGrenzen([1, 1], gruppenAnzahl: 0);

        bauen.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("gruppenAnzahl");
    }

    [Fact]
    public void KonfoederationsGrenzen_EineGruppe_AlleTeamsDesVerbandsInDerGruppe()
    {
        var grenzen = new KonfoederationsGrenzen([1, 1, 1, 2], gruppenAnzahl: 1);

        grenzen.Min(1).Should().Be(3);
        grenzen.Max(1).Should().Be(3);
    }

    // ── QuotenStand ─────────────────────────────────────────────────────────────────────────────────────

    [Fact]
    public void QuotenStand_Quote_UeberzaehligeBelegenFreiePlaetze()
    {
        var stand = new QuotenStand("Deutschland", Aktuell: 5, Anzahl: 3, Schluessel: 1);

        stand.Ueberzaehlig.Should().Be(2);
        stand.Besetzt.Should().Be(3);
        stand.Verletzt.Should().BeFalse();
    }

    [Fact]
    public void QuotenStand_Quote_ZuWenigeSindVerletztUndNichtUeberzaehlig()
    {
        var stand = new QuotenStand("Spanien", Aktuell: 1, Anzahl: 3, Schluessel: 2);

        stand.Ueberzaehlig.Should().Be(0);
        stand.Besetzt.Should().Be(1);
        stand.Verletzt.Should().BeTrue();
    }

    [Fact]
    public void QuotenStand_FreiePlaetze_BelegtIstDieAktuelleZahlUndNichtsIstUeberzaehlig()
    {
        var stand = new QuotenStand("Freie Plätze", Aktuell: 5, Anzahl: 3);

        stand.Ueberzaehlig.Should().Be(0);
        stand.Besetzt.Should().Be(5);
        stand.Verletzt.Should().BeTrue();
    }

    // ── RegelKontext.EinschraenkungenText ───────────────────────────────────────────────────────────────

    private static RegelKontext Regeln(bool land = false, bool gruppe = false, bool konfoederation = false) =>
        new(land, gruppe, HeimrechtNachLos: false, HeimrechtNachSetzliste: false, FreilosMoeglich: false,
            konfoederation, MitRueckspiel: false);

    [Theory]
    [InlineData(false, false, false, "keine")]
    [InlineData(true, false, false, "'Kein gleiches Land'")]
    [InlineData(false, true, false, "'Keine gleiche Gruppe'")]
    [InlineData(false, false, true, "'Konföderationsverteilung'")]
    [InlineData(true, true, false, "'Kein gleiches Land', 'Keine gleiche Gruppe'")]
    [InlineData(true, true, true, "'Kein gleiches Land', 'Keine gleiche Gruppe', 'Konföderationsverteilung'")]
    public void EinschraenkungenText_NenntNurDieWirksamenRegeln(bool land, bool gruppe, bool konfoederation, string erwartet) =>
        Regeln(land, gruppe, konfoederation).EinschraenkungenText.Should().Be(erwartet);

    // ── Teilnehmerpool: ohne Mannschaftszahl keine freien Plätze ────────────────────────────────────────

    [Fact]
    public void Stand_OhneMannschaftszahlDerRunde_KeineZeileFreiePlaetze()
    {
        var kandidaten = new[] { new AuswahlKandidat(101, "D1", 1, 10), new AuswahlKandidat(102, "D2", 1, 10) };
        var quoten = new Kontingentvorgabe([new LandesKontingent(1, "Deutschland", 2, null, null, null)], []);
        var pool = new Teilnehmerpool(quoten, kandidaten, Eingang: 0, new Dictionary<int, int>(), []);

        var stand = pool.Stand([101, 102]);

        stand.Landesquoten.Should().ContainSingle().Which.Name.Should().Be("Deutschland");
    }

    // ── VorbelegungsRaster: Gruppenphase ohne Gruppen ───────────────────────────────────────────────────

    [Fact]
    public void Gruppen_NullGruppen_KeineGruppeStattDivisionDurchNull() =>
        VorbelegungsRaster.Gruppen(Rundenart.Gruppenphase, gruppenAnzahl: 0, teamAnzahl: 8).Should().BeEmpty();

    // ── VorbelegungsZustaendigkeit ──────────────────────────────────────────────────────────────────────

    [Fact]
    public void FesteVorgabeSperrGrund_SchweizerSystem_Wortlaut() =>
        VorbelegungsZustaendigkeit.FesteVorgabeSperrGrund(Rundenart.SchweizerSystem).Should().Be(
            "Beim Schweizer System ergeben sich die Paarungen je Spieltag aus der Tabelle – feste Paarungen gibt es nicht.");

    [Fact]
    public void FesteVorgabeSperrGrund_KoRunde_Keiner() =>
        VorbelegungsZustaendigkeit.FesteVorgabeSperrGrund(Rundenart.KoRunde).Should().BeNull();
}
