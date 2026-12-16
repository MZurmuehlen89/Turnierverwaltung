using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Anzeige;
using Fussballturnierverwaltung.Web.Components.Anzeige;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#797 Schritt 1: Das Web zeichnet dieselbe Geometrie wie WinUI als SVG, die Farbe erbt es vom Knopf.</summary>
public class SpielfeldSymbolTests
{
    [Theory]
    [InlineData(SpielfeldDarstellung.Grundausrichtung, -2)]
    [InlineData(SpielfeldDarstellung.Grundausrichtung, 0)]
    [InlineData(SpielfeldDarstellung.Grundausrichtung, 2)]
    [InlineData(SpielfeldDarstellung.Flexibilitaet, -1)]
    [InlineData(SpielfeldDarstellung.Flexibilitaet, 1)]
    public async Task Zeichnet_jede_Form_der_Geometrie_mit_currentColor(SpielfeldDarstellung darstellung, int stufe)
    {
        await using var kontext = new BunitContext();

        var symbol = kontext.Render<SpielfeldSymbol>(p => p.Add(s => s.Darstellung, darstellung).Add(s => s.Stufe, stufe));

        var svg = symbol.Find("svg");
        svg.GetAttribute("aria-hidden").Should().Be("true");
        svg.GetAttribute("viewBox").Should().Be("0 0 64 24");
        symbol.FindAll("rect, polyline").Should().HaveCount(SpielfeldSymbolGeometrie.Formen(darstellung, stufe).Count);
        symbol.FindAll("rect, polyline").Should().OnlyContain(e =>
            e.GetAttribute("fill") == "currentColor" || e.GetAttribute("stroke") == "currentColor");
    }

    [Fact]
    public async Task Stufe_aendert_die_Lage_des_Blocks()
    {
        await using var kontext = new BunitContext();

        var symbol = kontext.Render<SpielfeldSymbol>(p => p.Add(s => s.Darstellung, SpielfeldDarstellung.Grundausrichtung).Add(s => s.Stufe, 0));
        symbol.FindAll("rect[fill='currentColor']")[^1].GetAttribute("x").Should().Be("24");

        symbol.Render(p => p.Add(s => s.Stufe, 2));
        symbol.FindAll("rect[fill='currentColor']")[^1].GetAttribute("x").Should().Be("42");
    }
}
