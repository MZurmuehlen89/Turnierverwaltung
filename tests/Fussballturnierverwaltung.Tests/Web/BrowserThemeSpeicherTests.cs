using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#794 K9: Das Theme gilt je Browser, Standard ist Hell, und das Web schreibt nicht in
/// <c>einstellungen.json</c>.</summary>
public class BrowserThemeSpeicherTests
{
    [Theory]
    [InlineData(null, ThemeModus.Hell)]
    [InlineData("", ThemeModus.Hell)]
    [InlineData("Dunkel", ThemeModus.Dunkel)]
    [InlineData("Hell", ThemeModus.Hell)]
    [InlineData("dunkel", ThemeModus.Hell)]
    [InlineData("Unsinn", ThemeModus.Hell)]
    public void AusCookie_NurDunkelSchaltetUm(string? wert, ThemeModus erwartet) =>
        BrowserThemeSpeicher.AusCookie(wert).Should().Be(erwartet);

    [Fact]
    public async Task NeueSitzung_OhneCookie_IstHell()
    {
        await using var umgebung = new WebUmgebung();
        await using var sitzung = umgebung.SitzungOeffnen();

        sitzung.ServiceProvider.GetRequiredService<ThemeService>().AktuellerModus.Should().Be(ThemeModus.Hell);
    }

    [Fact]
    public async Task Startwert_AusDemCookie_GiltFuerDieSitzung()
    {
        await using var umgebung = new WebUmgebung();
        await using var sitzung = umgebung.SitzungOeffnen();

        sitzung.ServiceProvider.GetRequiredService<BrowserThemeSpeicher>().StartwertSetzen(ThemeModus.Dunkel);

        sitzung.ServiceProvider.GetRequiredService<ThemeService>().AktuellerModus.Should().Be(ThemeModus.Dunkel);
    }

    [Fact]
    public async Task Umschalten_SpeichertImBrowser_UndNichtInDenEinstellungen()
    {
        await using var umgebung = new WebUmgebung();
        await using var sitzung = umgebung.SitzungOeffnen();
        var theme = sitzung.ServiceProvider.GetRequiredService<ThemeService>();

        theme.Umschalten();

        sitzung.ServiceProvider.GetRequiredService<IThemeSpeicher>().Should().BeOfType<BrowserThemeSpeicher>();
        sitzung.ServiceProvider.GetRequiredService<JsAttrappe>().Aufrufe.Should().ContainSingle()
            .Which.Argumente.Should().Equal(BrowserThemeSpeicher.COOKIE, "Dunkel");
    }
}
