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
        var ablage = kontext.Services.GetRequiredService<BildAblage>();

        var bild = kontext.Render<Bild>(p => p.Add(b => b.Daten, _png).Add(b => b.Ersatz, "⚽").Add(b => b.Alt, "Wappen"));

        var schluessel = Schluessel(bild);
        ablage.Holen(schluessel, out var inhalt).Should().BeTrue();
        inhalt.Should().Equal(_png);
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

    [Fact]
    public async Task AnderesBild_MeldetDasAlteAb()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var ablage = kontext.Services.GetRequiredService<BildAblage>();
        var bild = kontext.Render<Bild>(p => p.Add(b => b.Daten, _png));
        var alt = Schluessel(bild);

        bild.Render(p => p.Add(b => b.Daten, [0x89, 0x50, 0x4E, 0x47, 9]));

        ablage.Holen(alt, out _).Should().BeFalse();
        ablage.Holen(Schluessel(bild), out _).Should().BeTrue();
    }

    [Fact]
    public async Task OhneBildNachVorschau_MeldetAb()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var ablage = kontext.Services.GetRequiredService<BildAblage>();
        var bild = kontext.Render<Bild>(p => p.Add(b => b.Daten, _png));
        var schluessel = Schluessel(bild);

        bild.Render(p => p.Add(b => b.Daten, (byte[]?)null));

        ablage.Holen(schluessel, out _).Should().BeFalse();
    }

    [Fact]
    public async Task ZweiBilderGleichenInhalts_BleibtBisBeideEntferntSind()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var ablage = kontext.Services.GetRequiredService<BildAblage>();
        var liste = kontext.Render<Bild>(p => p.Add(b => b.Daten, _png));
        var vorschau = kontext.Render<Bild>(p => p.Add(b => b.Daten, (byte[])_png.Clone()));
        var schluessel = Schluessel(liste);

        vorschau.Render(p => p.Add(b => b.Daten, (byte[]?)null));
        ablage.Holen(schluessel, out _).Should().BeTrue();

        // Entfernen durch den Renderer, nicht Dispose von Hand: sonst fiele ein fehlendes IDisposable nicht auf.
        await kontext.DisposeComponentsAsync();
        ablage.Holen(schluessel, out _).Should().BeFalse();
    }

    private static string Schluessel(IRenderedComponent<Bild> bild) =>
        bild.Find("img").GetAttribute("src")!["/bild/".Length..];
}
