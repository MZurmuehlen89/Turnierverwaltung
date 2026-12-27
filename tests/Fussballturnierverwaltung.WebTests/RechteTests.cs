using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Was die drei Gruppen im echten Browser dürfen (#659 K4, K6, K7, K8): Der Administrator legt Turniere und
/// Benutzer über die Oberfläche an, ein zweites Gerät meldet sich mit der PIN an.</summary>
public sealed class RechteTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private BrowserSitzung _admin = null!;
    private BrowserSitzung _gast = null!;

    public async ValueTask InitializeAsync()
    {
        _admin = await BrowserSitzung.OeffnenAsync(server, browser, "admin");
        _gast = await BrowserSitzung.OeffnenAsync(server, browser, "gast", abgemeldetAuf: "/");
    }

    public async ValueTask DisposeAsync()
    {
        await _admin.DisposeAsync();
        await _gast.DisposeAsync();
    }

    [Fact]
    public async Task Turnierhelfer_TraegtErgebnisseEin_UndDerTurnierbaumZiehtNach()
    {
        var turnier = await new TurnierbaumTurniere(_admin.Seite).MiniTurnierMitHalbfinaleAsync();
        var seite = await AnmeldenAsync(turnier, "Turnierhelfer");
        await Expect(seite.GetByTestId("Hauptfenster.NurLesen")).ToHaveCountAsync(0);

        var turniere = new TurniereSeite(seite);
        await turniere.Menueeintrag.ClickAsync();
        await turniere.AuswaehlenAsync(turnier);
        await Expect(turniere.Feld("Name")).ToBeDisabledAsync();
        await OhneKnoepfeAsync(seite, "Neu", "Speichern", "Loeschen");

        var auslosung = new AuslosungSeite(seite);
        await auslosung.OeffnenAsync();
        await auslosung.TurnierWaehlenAsync(turnier);
        await OhneKnoepfeAsync(seite, "Neu", "Speichern", "Loeschen");
        var spielplan = new SpielplanSeite(seite);
        await spielplan.OeffnenAsync();
        await spielplan.RundeWaehlenAsync(TurnierbaumTurniere.HALBFINALE);
        await OhneKnoepfeAsync(seite, "Neu", "Loeschen", "Simulieren");

        await EintragenAsync(spielplan, seite, 0, 2, 1);
        await EintragenAsync(spielplan, seite, 1, 0, 3);

        var baum = new TurnierbaumSeite(seite);
        await Expect(baum.Element("KarteHeimTore").Filter(new LocatorFilterOptions { HasTextString = "2" })).ToHaveCountAsync(1);
        await Expect(baum.Element("KarteAuswaertsTore").Filter(new LocatorFilterOptions { HasTextString = "3" }))
            .ToHaveCountAsync(1);
        await Expect(seite.GetByTestId("Hauptfenster.Fehler")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Turnierleitung_RechteWechselnMitDemTurnier()
    {
        var (eigenes, fremdes) = (await TurnierAnlegenAsync(), await TurnierAnlegenAsync());
        // Steht im eigenen Turnier zur Auswahl
        await new BenutzerSeite(_admin.Seite).AnlegenAsync(fremdes, Name("Gesucht"));
        var seite = await AnmeldenAsync(eigenes, "Turnierleitung", fremdes);
        var turniere = new TurniereSeite(seite);
        await turniere.Menueeintrag.ClickAsync();

        await turniere.AuswaehlenAsync(eigenes);
        await Expect(turniere.Speichern).ToHaveCountAsync(1);
        await OhneKnoepfeAsync(seite, "Neu", "Loeschen");
        await seite.GetByTestId("Turniere.Reiter.Turnierteam").ClickAsync();
        await Expect(seite.GetByTestId("Zuordnung.NeueRolle").Locator("option"))
            .ToHaveTextAsync(["Zuschauer", "Turnierhelfer"]);
        await Expect(seite.GetByTestId("Zuordnung.Entfernen")).ToHaveCountAsync(0);
        await Expect(seite.GetByTestId("Zuordnung.Rechte")).ToBeVisibleAsync();

        await seite.GetByTestId("Turniere.Reiter.Turnierkopf").ClickAsync();
        await turniere.AuswaehlenAsync(fremdes);
        await Expect(turniere.Feld("Name")).ToBeDisabledAsync();
        await OhneKnoepfeAsync(seite, "Neu", "Speichern", "Loeschen");
        await seite.GetByTestId("Turniere.Reiter.Turnierteam").ClickAsync();
        await Expect(seite.GetByTestId("Turnierteam.Hinweis")).ToBeVisibleAsync();

        var auslosung = new AuslosungSeite(seite);
        await auslosung.OeffnenAsync();
        await auslosung.TurnierWaehlenAsync(eigenes);
        await Expect(seite.GetByTestId("Befehlsleiste.Neu")).ToHaveCountAsync(1);
        await auslosung.TurnierWaehlenAsync(fremdes);
        await OhneKnoepfeAsync(seite, "Neu");
    }

    [Fact]
    public async Task Zuschauer_SiehtNurZugeordneteUndFreigegebeneTurniere()
    {
        var zugeordnet = await TurnierAnlegenAsync();
        var verborgen = await TurnierAnlegenAsync();
        var freigegeben = await TurnierAnlegenAsync();
        var admin = new TurniereSeite(_admin.Seite);
        await admin.Feld("FuerAlleSichtbar").CheckAsync();
        await admin.SpeichernAsync();

        var seite = await AnmeldenAsync(zugeordnet, "Zuschauer");
        await Expect(seite.GetByTestId("Hauptfenster.NurLesen")).ToBeVisibleAsync();
        var turniere = new TurniereSeite(seite);
        await turniere.Menueeintrag.ClickAsync();
        await turniere.AuswaehlenAsync(freigegeben);

        await Expect(turniere.Feld("Name")).ToBeDisabledAsync();
        await OhneKnoepfeAsync(seite, "Neu", "Speichern", "Loeschen");
        await Expect(seite.GetByTestId("Turniere.AnsichtVorlagen")).ToHaveCountAsync(0);
        await turniere.AuswaehlenAsync(zugeordnet);
        await seite.GetByTestId("Turniere.Suche").FillAsync(verborgen);
        await Expect(turniere.Zeile(verborgen)).ToHaveCountAsync(0);
    }

    /// <summary>Wie <see cref="SpielplanSeite.ErgebnisAsync"/>, wartet aber auf die Zeile: Den Hinweis „hat bereits ein
    /// Ergebnis“ sieht nur, wer simulieren darf.</summary>
    private static async Task EintragenAsync(SpielplanSeite spielplan, IPage seite, int zeile, int heim, int auswaerts)
    {
        await spielplan.Zeilen.Nth(zeile).ClickAsync();
        await Expect(spielplan.Zeilen.Nth(zeile)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(spielplan.Feld("HeimTore")).ToHaveValueAsync("");
        await spielplan.StandAsync("Tore", heim, auswaerts);
        await seite.Keyboard.PressAsync("Control+s");
        await Expect(spielplan.Spalte("Ergebnis").Nth(zeile)).ToHaveTextAsync($"{heim}:{auswaerts}");
        await spielplan.BereitAsync();
    }

    /// <summary>Legt ein leeres Turnier an; es bleibt beim Administrator gewählt.</summary>
    private async Task<string> TurnierAnlegenAsync()
    {
        var name = TurniereSeite.EindeutigerName();
        var turniere = new TurniereSeite(_admin.Seite);
        await turniere.OeffnenAsync();
        await turniere.AnlegenAsync(name);
        return name;
    }

    /// <summary>Legt den Benutzer an und meldet das zweite Gerät mit seiner PIN an.</summary>
    private async Task<IPage> AnmeldenAsync(string turnier, string rolle, string? nurAnsehen = null)
    {
        var benutzer = new BenutzerSeite(_admin.Seite);
        var pin = await benutzer.AnlegenAsync(turnier, Name(rolle), rolle);
        if (nurAnsehen is not null) await benutzer.ZuordnenAsync(nurAnsehen, "Zuschauer");
        await BenutzerSeite.AnmeldenAsync(_gast.Seite, pin);
        await Expect(_gast.Seite.GetByTestId("Hauptfenster")).ToBeVisibleAsync();
        return _gast.Seite;
    }

    private static string Name(string anfang) => $"{anfang} {Guid.NewGuid().ToString("N")[..6]}";

    private static async Task OhneKnoepfeAsync(IPage seite, params string[] knoepfe)
    {
        foreach (var knopf in knoepfe)
            await Expect(seite.GetByTestId($"Befehlsleiste.{knopf}")).ToHaveCountAsync(0);
    }
}
