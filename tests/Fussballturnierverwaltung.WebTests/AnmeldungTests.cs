using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Anmeldung im echten Browser (#658 K2, K3, K4). Dass der Einmal-Link anmeldet, zeigt jede andere Testklasse:
/// Alle melden sich darüber an (<see cref="ChromiumBrowser.AdministratorAsync"/>).</summary>
public sealed partial class AnmeldungTests(WebServer server, ChromiumBrowser browser)
{
    [Fact]
    public async Task OhneAnmeldung_ErscheintDieAnmeldeseite_UndEineFalschePinWirdErklaert()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, abgemeldetAuf: "/");
        await Expect(sitzung.Seite).ToHaveURLAsync(Anmeldeseite());
        await Expect(sitzung.Seite.GetByLabel("PIN")).ToBeFocusedAsync();

        await sitzung.Seite.GetByLabel("PIN").FillAsync("0000 0000");
        await sitzung.Seite.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();

        await Expect(sitzung.Seite.GetByRole(AriaRole.Alert)).ToContainTextAsync("Code");
    }

    /// <summary>Das Skript liest den Teil hinter <c>#</c>, nimmt ihn aus der Adresse und schickt ihn ab.</summary>
    [Theory]
    [InlineData("/zugang#gibtesnicht")]
    [InlineData("/administrator#gibtesnicht")]
    public async Task UngueltigerCode_FuehrtMitMeldungZurAnmeldeseite_UndStehtNichtMehrInDerAdresse(string adresse)
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, abgemeldetAuf: adresse);

        await Expect(sitzung.Seite.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        sitzung.Seite.Url.Should().NotContain("gibtesnicht");
        await sitzung.Seite.GoBackAsync();
        sitzung.Seite.Url.Should().NotContain("gibtesnicht", "auch nicht im Verlauf");
    }

    [Fact]
    public async Task Abmelden_BeendetDieAnmeldung_AuchFuerZurueckUndNeuladen()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        await Expect(sitzung.Seite.GetByTestId("Hauptfenster.Benutzer")).ToHaveTextAsync("Administrator");

        await sitzung.Seite.GetByTestId("Hauptfenster.Abmelden").ClickAsync();
        browser.AdministratorVergessen();

        await Expect(sitzung.Seite.GetByTestId("Anmeldung.Hinweis")).ToHaveTextAsync("Du bist abgemeldet.");
        await sitzung.Seite.GotoAsync("/");
        await Expect(sitzung.Seite).ToHaveURLAsync(Anmeldeseite());
    }

    [GeneratedRegex("/anmelden")]
    private static partial Regex Anmeldeseite();
}
