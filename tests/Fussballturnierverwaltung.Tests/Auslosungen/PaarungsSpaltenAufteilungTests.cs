using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Issue #507: Aufteilung der Paarungen auf Seiten, Spalten und Zeilen. Grenzen wie in der App:
/// 8 Zeilen je Spalte, Spaltenbreite 380–480, Abstand 32. Platz für n Spalten = n·380 + (n−1)·32 Pixel
/// (zwei Spalten 792, drei 1204).</summary>
public class PaarungsSpaltenAufteilungTests
{
    private static readonly PaarungsSpaltenGrenzen _grenzen = new(8, 380, 480);

    private static PaarungsSpaltenAufteilung Berechnen(int anzahl, double breite, PaarungsSpaltenGrenzen? grenzen = null) =>
        PaarungsSpaltenAufteilung.Berechnen(anzahl, breite, grenzen ?? _grenzen);

    [Fact]
    public void ZwölfPaarungen_PlatzFuerZweiSpalten_EineSeiteSechsZeilen()
    {
        var a = Berechnen(12, 792);

        // 12/8 → 2 Spalten gesamt, 2 passen → 1 Seite; 12/2 = 6 Zeilen (statt 8 + 4)
        (a.Seiten, a.Spalten, a.Zeilen).Should().Be((1, 2, 6));
    }

    [Fact]
    public void ZweiUndDreissigPaarungen_PlatzFuerDreiSpalten_ZweiSeitenZweiSpaltenAchtZeilen()
    {
        var a = Berechnen(32, 1204);

        // 32/8 → 4 Spalten gesamt, 3 passen → 2 Seiten à 2 Spalten; 32/4 = 8 Zeilen (statt 24 + 8)
        (a.Seiten, a.Spalten, a.Zeilen).Should().Be((2, 2, 8));
    }

    [Fact]
    public void EinePaarung_EineSeiteEineSpalteEineZeile()
    {
        var a = Berechnen(1, 792);

        (a.Seiten, a.Spalten, a.Zeilen).Should().Be((1, 1, 1));
    }

    [Fact]
    public void BreiteNull_VorDemErstenLayout_MindestbreiteUndAufteilungWieBeiZweiSpalten()
    {
        var a = Berechnen(12, 0);

        (a.Seiten, a.Spalten, a.Zeilen).Should().Be((1, 2, 6));
        a.SpaltenBreite.Should().Be(380);
    }

    [Fact]
    public void KeinePaarung_WirftAusnahme() =>
        FluentActions.Invoking(() => Berechnen(0, 792)).Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void ErsterIndex_ZaehltSeitenweise()
    {
        var a = Berechnen(32, 1204);   // 2 Seiten à 2 Spalten à 8 Zeilen

        a.ErsterIndex(0).Should().Be(0);
        a.ErsterIndex(1).Should().Be(16);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void ZeilenVorgabeNullOderNegativ_ZaehltAlsEins(int zeilenVorgabe)
    {
        var a = Berechnen(3, 792, _grenzen with { ZeilenJeSpalte = zeilenVorgabe });

        // 3 Spalten gesamt bei 1 Zeile, 2 passen → 2 Seiten à 2 Spalten; 3/4 → 1 Zeile
        (a.Seiten, a.Spalten, a.Zeilen).Should().Be((2, 2, 1));
    }

    [Fact]
    public void SpaltenzahlWechselt_KnappUnterUndAufDemGrenzwert()
    {
        // 24 Paarungen = 3 Spalten gesamt. Drei Spalten brauchen 1204 Pixel.
        var knappDarunter = Berechnen(24, 1203);
        var aufDemGrenzwert = Berechnen(24, 1204);

        (knappDarunter.Seiten, knappDarunter.Spalten, knappDarunter.Zeilen).Should().Be((2, 2, 6));
        (aufDemGrenzwert.Seiten, aufDemGrenzwert.Spalten, aufDemGrenzwert.Zeilen).Should().Be((1, 3, 8));
    }

    [Theory]
    [InlineData(1204, 3, 380)]   // (1204 − 2·32) / 3
    [InlineData(792, 2, 380)]    // (792 − 32) / 2
    [InlineData(2000, 3, 480)]   // (2000 − 64) / 3 = 645 → auf 480 begrenzt
    [InlineData(100, 2, 34)]     // (100 − 32) / 2
    [InlineData(20, 2, 0)]       // (20 − 32) / 2 < 0 → auf 0 begrenzt
    public void Spaltenbreite_BleibtZwischenNullUndHoechstwert(double breite, int spalten, double erwartet)
    {
        // 24 Paarungen = 3 Spalten gesamt: ab 1204 Pixeln drei Spalten nebeneinander, darunter zwei
        var a = Berechnen(24, breite);

        a.Spalten.Should().Be(spalten);
        a.SpaltenBreite.Should().Be(erwartet);
    }
}
