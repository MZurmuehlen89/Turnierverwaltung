using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Web.Components.Shell;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Bereichsbild im Web (#808 K4): ohne Name nichts, beim Wechsel von Bild zu Bild blendet das neue über dem
/// alten ein. Auslieferung der Datei und Wechsel mit der Seite prüft Playwright (<c>StartUndMenueTests</c>).</summary>
public class BereichsbildTests
{
    [Fact]
    public async Task OhneName_ZeigtNichts()
    {
        await using var kontext = new BunitContext();

        var bild = kontext.Render<Bereichsbild>(p => p.Add(b => b.Name, null));

        bild.Markup.Trim().Should().BeEmpty();
    }

    [Fact]
    public async Task ErstesBild_BlendetNichtEin_DerWechselBlendetUeberDemAltenEin()
    {
        await using var kontext = new BunitContext();
        var bild = kontext.Render<Bereichsbild>(p => p.Add(b => b.Name, "bereich-laender"));
        bild.FindAll(".bereichsbild-ebene").Should().ContainSingle()
            .Which.ClassList.Should().NotContain("einblenden");

        bild.Render(p => p.Add(b => b.Name, "bereich-verbaende"));

        var ebenen = bild.FindAll(".bereichsbild-ebene");
        ebenen.Should().HaveCount(2);
        ebenen[0].GetAttribute("style").Should().Contain("bereich-laender.jpg");
        ebenen[1].GetAttribute("style").Should().Contain("bereich-verbaende.jpg");
        ebenen[1].ClassList.Should().Contain("einblenden");
    }
}
