using Fussballturnierverwaltung.Praesentation.Anzeige;

namespace Fussballturnierverwaltung.Tests.Praesentation;

public class SpielfeldSymbolGeometrieTests
{
    private static IEnumerable<SpielfeldRechteck> Bloecke(SpielfeldDarstellung d, int stufe) =>
        SpielfeldSymbolGeometrie.Formen(d, stufe).OfType<SpielfeldRechteck>().Where(r => r.Rolle == SpielfeldFormRolle.Block);

    [Theory]
    [InlineData(SpielfeldDarstellung.Grundausrichtung, 0)]
    [InlineData(SpielfeldDarstellung.Flexibilitaet, 0)]
    public void Feld_ist_in_jeder_Darstellung_gleich(SpielfeldDarstellung d, int stufe)
    {
        var feld = SpielfeldSymbolGeometrie.Formen(d, stufe).Where(f => f.Rolle == SpielfeldFormRolle.Feld).ToList();

        Assert.Equal(3, feld.Count);
        Assert.All(feld, f => Assert.Equal(0.45, f.Deckkraft));
    }

    [Theory]
    [InlineData(-2, 6)]
    [InlineData(-1, 15)]
    [InlineData(0, 24)]
    [InlineData(1, 33)]
    [InlineData(2, 42)]
    public void Grundausrichtung_setzt_den_Block_je_Stufe(int stufe, double x)
    {
        var block = Assert.Single(Bloecke(SpielfeldDarstellung.Grundausrichtung, stufe));

        Assert.Equal(x, block.X);
        Assert.Equal(1, block.Deckkraft);
    }

    [Theory]
    [InlineData(-2, 1, -1)]
    [InlineData(-1, 1, -1)]
    [InlineData(0, 0, 0)]
    [InlineData(1, 1, 1)]
    [InlineData(2, 1, 1)]
    public void Grundausrichtung_hat_den_Pfeil_nur_ausserhalb_der_Mitte(int stufe, int linienzuege, int richtung)
    {
        var zuege = SpielfeldSymbolGeometrie.Formen(SpielfeldDarstellung.Grundausrichtung, stufe)
            .OfType<SpielfeldLinienzug>().Where(l => l.Rolle == SpielfeldFormRolle.Block).ToList();

        Assert.Equal(linienzuege * 2, zuege.Count);
        if (richtung == 0) return;
        var spitze = zuege[1].Punkte[1];
        var schaft = zuege[0].Punkte;
        Assert.Equal(richtung, Math.Sign(schaft[1].X - schaft[0].X));
        Assert.Equal(12, spitze.Y);
    }

    [Fact]
    public void Flexibilitaet_starr_zeigt_Fixpunkt_und_einen_Block()
    {
        var formen = SpielfeldSymbolGeometrie.Formen(SpielfeldDarstellung.Flexibilitaet, -1);

        var block = Assert.Single(Bloecke(SpielfeldDarstellung.Flexibilitaet, -1));
        Assert.Equal(27, block.X);
        Assert.Equal(2, formen.OfType<SpielfeldLinienzug>().Count(l => l.Rolle == SpielfeldFormRolle.Block));
    }

    [Theory]
    [InlineData(0, 9)]
    [InlineData(1, 18)]
    public void Flexibilitaet_zeigt_blasse_Kopien_im_Abstand_der_Weite(int stufe, double weite)
    {
        var bloecke = Bloecke(SpielfeldDarstellung.Flexibilitaet, stufe).ToList();

        Assert.Equal(3, bloecke.Count);
        Assert.Equal([27 - weite, 27 + weite, 27], bloecke.Select(b => b.X));
        Assert.Equal([0.25, 0.25, 1], bloecke.Select(b => b.Deckkraft));
    }
}
