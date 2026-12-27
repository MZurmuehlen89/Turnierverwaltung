using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Ein Helfer im echten Browser (#658 K5, K7, K8): Der Administrator legt den Zugang über die Seite an, ein
/// zweites Gerät meldet sich mit der PIN an. Die Anmeldung per QR-Link prüft <c>WebZugriffTests</c>: Den Schlüssel gibt
/// die Oberfläche nur als Bild heraus. Die PIN steht in keiner Testmeldung (K11).</summary>
public sealed class HelferTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private BrowserSitzung _admin = null!;
    private BrowserSitzung _helfer = null!;

    public async ValueTask InitializeAsync()
    {
        _admin = await BrowserSitzung.OeffnenAsync(server, browser, "admin");
        _helfer = await BrowserSitzung.OeffnenAsync(server, browser, "helfer", abgemeldetAuf: "/");
    }

    public async ValueTask DisposeAsync()
    {
        await _admin.DisposeAsync();
        await _helfer.DisposeAsync();
    }

    [Fact]
    public async Task Helfer_MeldetSichMitPinAn_SiehtAllesUndKannNichtsAendern()
    {
        var turnier = await new TurnierbaumTurniere(_admin.Seite).MiniTurnierMitHalbfinaleAsync();
        var bezeichnung = $"Feld 1 {Guid.NewGuid().ToString("N")[..6]}";
        var pin = await new HelferZugaengeSeite(_admin.Seite).AnlegenAsync(turnier, bezeichnung);

        await HelferZugaengeSeite.AnmeldenAsync(_helfer.Seite, pin);

        var seite = _helfer.Seite;
        await Expect(seite.GetByTestId("Hauptfenster.Benutzer")).ToHaveTextAsync(bezeichnung);
        await Expect(seite.GetByTestId("Hauptfenster.NurLesen")).ToBeVisibleAsync();
        await Expect(seite.GetByTestId("Navigation.HelferZugaenge")).ToHaveCountAsync(0);

        var spielplan = new SpielplanSeite(seite);
        await new AuslosungSeite(seite).OeffnenAsync();
        await new AuslosungSeite(seite).TurnierWaehlenAsync(turnier);
        await spielplan.OeffnenAsync();
        await spielplan.RundeWaehlenAsync(TurnierbaumTurniere.HALBFINALE);
        await KeineSchreibaktionenAsync(seite);
        await Expect(new TurnierbaumSeite(seite).Karten.First).ToBeVisibleAsync();
        await seite.GetByTestId("Turnierdurchfuehrung.Reiter.Statistik").ClickAsync();
        await KeineSchreibaktionenAsync(seite);
        await Expect(seite.GetByTestId("Hauptfenster.Fehler")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Sperren_BeendetDieOffeneSeiteDesHelfers_UndDerCodeGiltNichtMehr()
    {
        var turnier = TurniereSeite.EindeutigerName();
        var turniere = new TurniereSeite(_admin.Seite);
        await turniere.OeffnenAsync();
        await turniere.AnlegenAsync(turnier);
        var zugaenge = new HelferZugaengeSeite(_admin.Seite);
        var pin = await zugaenge.AnlegenAsync(turnier, $"Feld 2 {Guid.NewGuid().ToString("N")[..6]}");
        await HelferZugaengeSeite.AnmeldenAsync(_helfer.Seite, pin);
        await Expect(_helfer.Seite.GetByTestId("Hauptfenster")).ToBeVisibleAsync();

        await zugaenge.SperrenAsync();

        // Die offene Seite prüft alle 15 s, ob ihr Zugang noch gilt (K7: höchstens 30 s)
        await Expect(_helfer.Seite.GetByLabel("PIN")).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 30_000 });
        await HelferZugaengeSeite.AnmeldenAsync(_helfer.Seite, pin);
        await Expect(_helfer.Seite.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await Expect(_helfer.Seite).ToHaveURLAsync(new Regex("/anmelden"));
    }

    private static async Task KeineSchreibaktionenAsync(IPage seite)
    {
        foreach (var aktion in new[] { "Neu", "Speichern", "Loeschen", "Simulieren" })
            await Expect(seite.GetByTestId($"Befehlsleiste.{aktion}")).ToHaveCountAsync(0);
    }
}
