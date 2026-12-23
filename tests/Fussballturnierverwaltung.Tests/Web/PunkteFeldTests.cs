using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Formular;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#829: Das Punktefeld zeichnet sich nur bei neuem Wert, damit sein Handler derselbe bleibt (lange Listen).</summary>
public class PunkteFeldTests
{
    [Fact]
    public async Task NeuSetzen_ZeichnetNurBeiGeaendertemWertOderAndererZeile()
    {
        await using var kontext = new BunitContext();
        var zeile = new RanglistenEintragZeile { Objekt = new(1, "Argentinien", [], null, null), PunkteText = "5" };
        var feld = kontext.Render<PunkteFeld>(p => p.Add(f => f.Zeile, zeile));

        feld.Render(p => p.Add(f => f.Zeile, zeile));
        feld.RenderCount.Should().Be(1);

        zeile.PunkteText = "7";
        feld.Render(p => p.Add(f => f.Zeile, zeile));
        feld.Find("input").GetAttribute("value").Should().Be("7");

        feld.Render(p => p.Add(f => f.Zeile, new RanglistenEintragZeile { Objekt = new(2, "Brasilien", [], null, null), PunkteText = "7" }));
        feld.Find("input").GetAttribute("aria-label").Should().Be("Punkte Brasilien");
    }
}
