using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Web.Bilder;
using Fussballturnierverwaltung.Web.Components.Anzeige;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#797 K4: Das Markup nennt <c>/bild/{schlüssel}</c>, nie eine data-URI.</summary>
public class BildTests
{
    private static readonly byte[] _png = [0x89, 0x50, 0x4E, 0x47, 1, 2, 3];

    [Fact]
    public async Task MitDaten_ZeigtBildAdresseStattDataUri()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var schluessel = kontext.Services.GetRequiredService<BildAblage>().Schluessel(_png);

        var bild = kontext.Render<Bild>(p => p.Add(b => b.Daten, _png).Add(b => b.Ersatz, "⚽").Add(b => b.Alt, "Wappen"));

        bild.Find("img").GetAttribute("src").Should().Be($"/bild/{schluessel}");
        bild.Markup.Should().NotContain("data:");
        bild.Find("img").GetAttribute("alt").Should().Be("Wappen");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(new byte[0])]
    public async Task OhneDaten_ZeigtDasErsatzsymbolVersteckt(byte[]? daten)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var bild = kontext.Render<Bild>(p => p.Add(b => b.Daten, daten).Add(b => b.Ersatz, "⚽"));

        bild.FindAll("img").Should().BeEmpty();
        bild.Find(".bild-ersatz").TextContent.Should().Be("⚽");
        bild.Find(".bild-ersatz").GetAttribute("aria-hidden").Should().Be("true");
    }
}
