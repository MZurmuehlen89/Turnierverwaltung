using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Tests.Tabelle;

/// <summary>Issue #617: exakte Zahlenwerte der Verlaufs-Geometrie (Mutationslücken in
/// <c>VerlaufDiagrammRechner</c>). Konstanten: RAND_LINKS 36, RAND_RECHTS 180, RAND_OBEN 8, RAND_UNTEN 28,
/// MIN_SPALTENBREITE 24, Zeilenhöhe 22 (bis 20 Plätze) bzw. 14 (ab 21 Plätzen). Die erwarteten Werte stehen als
/// Rechenweg im Kommentar, nicht aus der Formel des Codes abgeleitet.</summary>
public class VerlaufDiagrammLayoutTests
{
    // Jede Mannschaft liegt an jedem Spieltag auf ihrem Platz (Mannschaft n = Platz n).
    private static TabellenVerlauf Liga(int mannschaften, int spieltage) =>
        new(null, [.. Enumerable.Range(1, spieltage)], mannschaften,
            [.. Enumerable.Range(1, mannschaften).Select(platz => new MannschaftsVerlauf(
                new Mannschaft { Id = platz, Name = $"Team {platz}" },
                [.. Enumerable.Range(1, spieltage).Select(s => new VerlaufPunkt(s, platz, 0, s, []))]))]);

    private static VerlaufDiagrammLayout Berechnen(int mannschaften, int spieltage, double breite) =>
        VerlaufDiagrammRechner.Berechnen(Liga(mannschaften, spieltage), [], breite);

    [Fact]
    public void Berechnen_20Plaetze_ZeileIst22()
    {
        var layout = Berechnen(20, 3, 600);

        // PlotUnten = 8 + 20 * 22 = 448; Hoehe = 448 + 28 = 476
        layout.PlotUnten.Should().Be(448);
        layout.Hoehe.Should().Be(476);
    }

    [Fact]
    public void Berechnen_21Plaetze_ZeileIst14()
    {
        var layout = Berechnen(21, 3, 600);

        // PlotUnten = 8 + 21 * 14 = 302; Hoehe = 302 + 28 = 330
        layout.PlotUnten.Should().Be(302);
        layout.Hoehe.Should().Be(330);
    }

    [Fact]
    public void Berechnen_ZuSchmal_BreiteWirdMindestbreite()
    {
        // 4 Spieltage: 36 + 180 + 24 * 3 = 288; PlotRechts = 288 - 180 = 108
        var layout = Berechnen(4, 4, 100);

        layout.Breite.Should().Be(288);
        layout.PlotRechts.Should().Be(108);
    }

    [Fact]
    public void Berechnen_BreiteReicht_BleibtUnveraendert()
    {
        // PlotRechts = 600 - 180 = 420; Mindestbreite für 3 Spieltage wäre nur 36 + 180 + 48 = 264
        var layout = Berechnen(4, 3, 600);

        layout.Breite.Should().Be(600);
        layout.PlotLinks.Should().Be(36);
        layout.PlotRechts.Should().Be(420);
    }

    [Fact]
    public void Berechnen_PlatzY_UndHoehe()
    {
        var layout = Berechnen(4, 3, 600);

        // Zeile 22, PlotOben 8: Y(Platz) = 8 + (Platz - 0.5) * 22 → 19, 41, 63, 85; PlotUnten = 8 + 4 * 22 = 96
        layout.Linien.Select(l => l.Punkte[0].Y).Should().Equal(19, 41, 63, 85);
        layout.PlatzMarken.Select(m => m.Position).Should().Equal(19, 41, 63, 85);
        layout.PlotUnten.Should().Be(96);
        layout.Hoehe.Should().Be(124); // 96 + 28
    }

    [Fact]
    public void Berechnen_EinSpieltag_XInDerMitteUndSpalteMitHalberBreiteRandUeberstand()
    {
        var layout = Berechnen(2, 1, 600);

        // X = (36 + 420) / 2 = 228; Links = 36 - 24 / 2 = 24; Rechts = 420 + 24 / 2 = 432
        layout.Linien[0].Punkte.Single().X.Should().Be(228);
        var spalte = layout.Spalten.Single();
        spalte.X.Should().Be(228);
        spalte.Links.Should().Be(24);
        spalte.Rechts.Should().Be(432);
        layout.SpieltagMarken.Select(m => (m.Position, m.Text)).Should().Equal((228.0, "1"));
    }

    [Fact]
    public void Berechnen_DreiSpieltage_SpaltengrenzenAmRandUndInDerMitte()
    {
        var spalten = Berechnen(2, 3, 600).Spalten;

        // PlotLinks 36, PlotRechts 420 → X = 36, 228, 420
        // Spalte 1: Links = 36 - 12 = 24, Rechts = (36 + 228) / 2 = 132
        // Spalte 2: Links = 132, Rechts = (228 + 420) / 2 = 324
        // Spalte 3: Links = 324, Rechts = 420 + 12 = 432
        spalten.Select(s => s.X).Should().Equal(36, 228, 420);
        spalten.Select(s => s.Links).Should().Equal(24, 132, 324);
        spalten.Select(s => s.Rechts).Should().Equal(132, 324, 432);
    }

    [Fact]
    public void Berechnen_DreiSpieltage_JederSpieltagIstBeschriftet()
    {
        var marken = Berechnen(2, 3, 600).SpieltagMarken;

        marken.Select(m => (m.Position, m.Text)).Should().Equal((36.0, "1"), (228.0, "2"), (420.0, "3"));
    }

    [Fact]
    public void Berechnen_34SpieltageImSchmalenFenster_JederSpieltagIstBeschriftetImMindestabstand()
    {
        var marken = Berechnen(2, 34, 300).SpieltagMarken;

        // Das Diagramm wird breiter statt die Beschriftung auszudünnen (#760): X = 36 + 24 * Index
        marken.Should().HaveCount(34);
        marken.Select(m => m.Position).Should().Equal(Enumerable.Range(0, 34).Select(i => 36.0 + 24 * i));
    }

    [Fact]
    public void Berechnen_21Plaetze_BeschriftetPlatz1JedenFuenftenUndLetzten()
    {
        var marken = Berechnen(21, 3, 600).PlatzMarken;

        marken.Select(m => m.Text).Should().Equal("1", "5", "10", "15", "20", "21");
    }

    [Fact]
    public void Berechnen_20Plaetze_BeschriftetJedenPlatz()
    {
        var marken = Berechnen(20, 3, 600).PlatzMarken;

        // Y(Platz) = 8 + (Platz - 0.5) * 22 → Platz 1 = 19, Platz 20 = 8 + 19.5 * 22 = 437
        marken.Select(m => m.Text).Should().Equal(Enumerable.Range(1, 20).Select(p => p.ToString()));
        marken[0].Position.Should().Be(19);
        marken[^1].Position.Should().Be(437);
    }
}
