using FluentAssertions;
using Fussballturnierverwaltung.Application.Simulation;

namespace Fussballturnierverwaltung.Tests.Simulation;

/// <summary>Issue #507: Geometrie des Zeitstrahls. Erwartete Werte stehen als Rechenweg im Kommentar.</summary>
public class ZeitstrahlLayoutTests
{
    [Fact]
    public void Regulaer_Breite183_MinutenLiegenAufDenSegmenten()
    {
        // nutzbar = 183 - 1 Lücke à 3 = 180; je Halbzeit 90 px
        var layout = new ZeitstrahlLayout(183, mitVerlaengerung: false);

        layout.SegmentBreiten.Should().Equal(90, 90);
        layout.XFuerMinute(0).Should().Be(0);
        layout.XFuerMinute(45).Should().Be(90);
        layout.XFuerMinute(46).Should().Be(95);   // 90 + 3 + 2
        layout.XFuerMinute(90).Should().Be(183);  // 90 + 3 + 90
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(130, 183)]
    public void Regulaer_MinutenAusserhalbLiegenAufDemRand(int minute, double erwartet) =>
        new ZeitstrahlLayout(183, false).XFuerMinute(minute).Should().Be(erwartet);

    [Fact]
    public void Verlaengerung_Breite249_MinutenLiegenAufDenSegmenten()
    {
        // nutzbar = 249 - 3 Lücken à 3 = 240; Segmente 90, 90, 30, 30
        var layout = new ZeitstrahlLayout(249, mitVerlaengerung: true);

        layout.SegmentBreiten.Should().Equal(90, 90, 30, 30);
        layout.XFuerMinute(90).Should().Be(183);   // 90 + 3 + 90
        layout.XFuerMinute(105).Should().Be(216);  // 183 + 3 + 30
        layout.XFuerMinute(120).Should().Be(249);  // 216 + 3 + 30
    }

    // #805: die Web-Oberfläche setzt die Marker ohne Pixelbreite in ihren Abschnitt
    [Theory]
    [InlineData(-5, false, 0, 0.0)]
    [InlineData(0, false, 0, 0.0)]
    [InlineData(45, false, 0, 1.0)]
    [InlineData(54, false, 1, 0.2)]
    [InlineData(130, false, 1, 1.0)]
    [InlineData(90, true, 1, 1.0)]
    [InlineData(93, true, 2, 0.2)]
    [InlineData(120, true, 3, 1.0)]
    public void Lage_NenntAbschnittUndAnteilDarin(int minute, bool mitVerlaengerung, int abschnitt, double anteil) =>
        ZeitstrahlLayout.Lage(minute, mitVerlaengerung).Should().Be((abschnitt, anteil));

    [Theory]
    [InlineData(false, new[] { 45, 45 })]
    [InlineData(true, new[] { 45, 45, 15, 15 })]
    public void Dauern_NenntDieLaengeJeAbschnitt(bool mitVerlaengerung, int[] minuten) =>
        ZeitstrahlLayout.Dauern(mitVerlaengerung).Should().Equal(minuten);

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(-10)]
    public void Breite_NullOderKleinerAlsLuecken_AlleSegmenteNullBreit(double breite)
    {
        new ZeitstrahlLayout(breite, false).SegmentBreiten.Should().OnlyContain(b => b == 0);
        new ZeitstrahlLayout(breite, true).SegmentBreiten.Should().OnlyContain(b => b == 0);
    }

    [Fact]
    public void SpaltenBreite_Regulaer_VerlaengerungsspaltenSindNull()
    {
        // Spalten der Leiste: Segment, Lücke, Segment, Lücke, Segment, Lücke, Segment
        var layout = new ZeitstrahlLayout(183, false);

        Enumerable.Range(0, 7).Select(layout.SpaltenBreite).Should().Equal(90, 3, 90, 0, 0, 0, 0);
    }

    [Fact]
    public void SpaltenBreite_Verlaengerung_AlleSpaltenBelegt()
    {
        var layout = new ZeitstrahlLayout(249, true);

        Enumerable.Range(0, 7).Select(layout.SpaltenBreite).Should().Equal(90, 3, 90, 3, 30, 3, 30);
    }
}
