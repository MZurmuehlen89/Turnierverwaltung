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
        var pin = await new BenutzerSeite(_admin.Seite).AnlegenAsync(turnier, bezeichnung);
        // Dieselbe Zuordnung vom Turnier aus (#847 K3)
        await TurnierteamOeffnenAsync(_admin.Seite, turnier);
        await Expect(_admin.Seite.GetByTestId("Zuordnung.Name")).ToContainTextAsync(bezeichnung);

        await BenutzerSeite.AnmeldenAsync(_helfer.Seite, pin);

        var seite = _helfer.Seite;
        await Expect(seite.GetByTestId("Hauptfenster.Benutzer")).ToHaveTextAsync(bezeichnung);
        await Expect(seite.GetByTestId("Hauptfenster.NurLesen")).ToBeVisibleAsync();
        await Expect(seite.GetByTestId("Navigation.Benutzer")).ToHaveCountAsync(0);

        // Das Turnierteam verwaltet nur der App-Administrator (#847 K9)
        var turniere = new TurniereSeite(seite);
        // Ohne „Neu“ steht vor der Auswahl kein Formular da, auf das OeffnenAsync warten könnte
        await turniere.Menueeintrag.ClickAsync();
        await turniere.AuswaehlenAsync(turnier);
        await Expect(seite.GetByTestId("Turniere.Reiter.Turnierkopf")).ToBeVisibleAsync();
        await Expect(seite.GetByTestId("Turniere.Reiter.Turnierteam")).ToHaveCountAsync(0);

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

        // Weiter im Menü, während der Reiter noch lädt (#850)
        await seite.GetByTestId("Turnierdurchfuehrung.Reiter.Auslosung").ClickAsync();
        await seite.GetByTestId("Turnierdurchfuehrung.Reiter.Statistik").ClickAsync();
        await turniere.Menueeintrag.ClickAsync();
        await Expect(seite.GetByTestId("Turniere.Reiter.Turnierkopf")).ToBeVisibleAsync();
        await Expect(seite.GetByTestId("Hauptfenster.Fehler")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Deaktivieren_BeendetDieOffeneSeiteDesHelfers_UndDerCodeGiltNichtMehr()
    {
        var turnier = TurniereSeite.EindeutigerName();
        var turniere = new TurniereSeite(_admin.Seite);
        await turniere.OeffnenAsync();
        await turniere.AnlegenAsync(turnier);
        var zugaenge = new BenutzerSeite(_admin.Seite);
        var name = $"Feld 2 {Guid.NewGuid().ToString("N")[..6]}";
        var pin = await zugaenge.AnlegenAsync(turnier, name);
        await BenutzerSeite.AnmeldenAsync(_helfer.Seite, pin);
        await Expect(_helfer.Seite.GetByTestId("Hauptfenster")).ToBeVisibleAsync();

        await zugaenge.DeaktivierenAsync(name);

        // Die offene Seite prüft alle 15 s, ob ihr Zugang noch gilt (K5: höchstens 30 s)
        await Expect(_helfer.Seite.GetByLabel("PIN")).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 30_000 });
        await BenutzerSeite.AnmeldenAsync(_helfer.Seite, pin);
        await Expect(_helfer.Seite.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        await Expect(_helfer.Seite).ToHaveURLAsync(new Regex("/anmelden"));
    }

    /// <summary>#847 K6, K14: Knopf und Hinweis folgen der Turnierliste im Formular, ohne neu zu laden.</summary>
    [Fact]
    public async Task ZugeordneterBenutzer_LaesstSichErstNachDemEntfernenLoeschen()
    {
        var turnier = TurniereSeite.EindeutigerName();
        var turniere = new TurniereSeite(_admin.Seite);
        await turniere.OeffnenAsync();
        await turniere.AnlegenAsync(turnier);
        await new BenutzerSeite(_admin.Seite).AnlegenAsync(turnier, $"Feld 3 {Guid.NewGuid().ToString("N")[..6]}");
        var loeschen = _admin.Seite.GetByTestId("Befehlsleiste.Loeschen");
        var hinweis = _admin.Seite.GetByTestId("Benutzer.LoeschHinweis");
        await Expect(loeschen).ToBeDisabledAsync();
        await Expect(hinweis).ToBeVisibleAsync();

        await _admin.Seite.GetByTestId("Zuordnung.Entfernen").ClickAsync();
        await Expect(loeschen).ToBeDisabledAsync();
        await new BenutzerSeite(_admin.Seite).SpeichernAsync();

        await Expect(hinweis).ToHaveCountAsync(0);
        await Expect(loeschen).ToBeEnabledAsync();
    }

    /// <summary>#864 K2–K4: Ein Code ersetzt eine bestehende Anmeldung nur nach Rückfrage.</summary>
    [Fact]
    public async Task AngemeldeterHelfer_WechseltDasKontoNurNachRueckfrage()
    {
        var turnier = TurniereSeite.EindeutigerName();
        var turniere = new TurniereSeite(_admin.Seite);
        await turniere.OeffnenAsync();
        await turniere.AnlegenAsync(turnier);
        var name = $"Feld 4 {Guid.NewGuid().ToString("N")[..6]}";
        var pin = await new BenutzerSeite(_admin.Seite).AnlegenAsync(turnier, name);
        await BenutzerSeite.AnmeldenAsync(_helfer.Seite, pin);
        var seite = _helfer.Seite;
        await Expect(seite.GetByTestId("Hauptfenster.Benutzer")).ToHaveTextAsync(name);
        var link = (await server.AdministratorLinkAsync()).AbsoluteUri;

        await seite.GotoAsync(link);
        await Expect(seite.GetByTestId("Anmeldung.Rueckfrage")).ToContainTextAsync(name);
        seite.Url.Should().NotContain("#", "der Code steht auch während der Rückfrage nicht in der Adresse");
        await seite.GetByRole(AriaRole.Link, new() { Name = "Angemeldet bleiben" }).ClickAsync();
        await Expect(seite.GetByTestId("Hauptfenster.Benutzer")).ToHaveTextAsync(name);

        await seite.GotoAsync(link);
        await Expect(seite.GetByTestId("Anmeldung.Rueckfrage")).ToBeVisibleAsync();
        // Während die Rückfrage offen steht, endet die Anmeldung in einem zweiten Tab: Der Wechsel muss trotzdem gehen
        var zweiterTab = await _helfer.Kontext.NewPageAsync();
        await zweiterTab.GotoAsync("/");
        await zweiterTab.GetByTestId("Hauptfenster.Abmelden").ClickAsync();
        await zweiterTab.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(zweiterTab.GetByTestId("Anmeldung.Hinweis")).ToBeVisibleAsync();
        await seite.GetByRole(AriaRole.Button, new() { Name = "Neu anmelden" }).ClickAsync();
        // Gelingt nur, wenn der Einmal-Link durch das Ablehnen nicht verbraucht war
        await Expect(seite.GetByTestId("Hauptfenster.Benutzer")).ToHaveTextAsync("Administrator");

        // K4: kein Kontowechsel, also keine Rückfrage
        await seite.GotoAsync((await server.AdministratorLinkAsync()).AbsoluteUri);
        await Expect(seite.GetByTestId("Hauptfenster.Benutzer")).ToHaveTextAsync("Administrator");
    }

    private static async Task TurnierteamOeffnenAsync(IPage seite, string turnier)
    {
        var turniere = new TurniereSeite(seite);
        await turniere.OeffnenAsync();
        await turniere.AuswaehlenAsync(turnier);
        await seite.GetByTestId("Turniere.Reiter.Turnierteam").ClickAsync();
    }

    private static async Task KeineSchreibaktionenAsync(IPage seite)
    {
        foreach (var aktion in new[] { "Neu", "Speichern", "Loeschen", "Simulieren" })
            await Expect(seite.GetByTestId($"Befehlsleiste.{aktion}")).ToHaveCountAsync(0);
    }
}
