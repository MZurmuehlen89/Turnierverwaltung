using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Anmeldeprotokoll im echten Browser (#846 K8, K10): Eine abgelehnte PIN steht danach für den Administrator auf der
/// Seite. Was protokolliert wird, prüfen die Unit-Tests.</summary>
public sealed class AnmeldeprotokollTests(WebServer server, ChromiumBrowser browser)
{
    [Fact]
    public async Task FalschePin_StehtImProtokoll_UndDieAnmeldeseiteKuendigtDasAn()
    {
        await using var gast = await BrowserSitzung.OeffnenAsync(server, browser, "gast", abgemeldetAuf: "/");
        await Expect(gast.Seite.GetByTestId("Anmeldung.Protokollhinweis")).ToContainTextAsync("protokolliert");
        await BenutzerSeite.AnmeldenAsync(gast.Seite, "0000 0000");
        await Expect(gast.Seite.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();

        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        await sitzung.Seite.GetByTestId("Navigation.Anmeldeprotokoll").ClickAsync();

        await Expect(sitzung.Seite.GetByTestId("Anmeldeprotokoll.ListeTitel")
            .Filter(new LocatorFilterOptions { HasTextString = "Abgelehnt" }).First).ToBeVisibleAsync();
        await Expect(sitzung.Seite.GetByTestId("Anmeldeprotokoll.ListeDetail")
            .Filter(new LocatorFilterOptions { HasTextString = "Code unbekannt" }).First).ToContainTextAsync("127.0.0.1");
    }
}
