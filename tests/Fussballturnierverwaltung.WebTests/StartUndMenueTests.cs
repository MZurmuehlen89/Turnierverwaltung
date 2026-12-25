using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Start und Menü der Web-Oberfläche (#796, K5): Die Startseite steht, und jeder Menüeintrag zeigt seine Seite
/// oder den Hinweis „Diese Seite gibt es im Browser noch nicht.“ – nie die Fehleranzeige. Wächst das Menü mit den
/// Bereichs-Issues (#797 ff.), prüft der Durchlauf neue Einträge ohne Änderung mit.</summary>
public sealed class StartUndMenueTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private BrowserSitzung _sitzung = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync() => _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Startseite_ZeigtHauptfensterImHellenModusUndDenHinweisZurSeitenwahl()
    {
        await Expect(Seite.GetByTestId("Hauptfenster")).Not.ToHaveClassAsync(new System.Text.RegularExpressions.Regex("dunkel"));
        await Expect(Seite.GetByTestId("Hauptfenster.Menue")).ToBeVisibleAsync();
        await Expect(Seite.GetByText("Bitte im Menü eine Seite wählen.")).ToBeVisibleAsync();
        await Expect(Seite.GetByTestId("Hauptfenster.Fehler")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task JederMenueEintrag_ZeigtSeiteOderHinweis_NieDieFehleranzeige()
    {
        var eintraege = Seite.Locator("[data-testid^='Navigation.']");
        var anzahl = await eintraege.CountAsync();
        Assert.True(anzahl > 0, "Das Menü hat keinen Eintrag.");

        for (var i = 0; i < anzahl; i++)
        {
            var eintrag = eintraege.Nth(i);
            var titel = await eintrag.InnerTextAsync();

            await eintrag.ClickAsync();

            await Expect(eintrag, $"Eintrag „{titel}“ wird aktiv").ToHaveAttributeAsync("data-status", "Aktiv");
            await Expect(Seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
            await Expect(Seite.GetByTestId("Hauptfenster.Fehler"), $"Fehleranzeige bei „{titel}“").ToHaveCountAsync(0);
            await Expect(Seite.Locator("section.seite").GetByText("Bitte im Menü eine Seite wählen."))
                .ToHaveCountAsync(0);
        }
    }

    [Fact]
    public async Task Bereichsbild_WechseltMitDerSeite_WirdAusgeliefert_UndDasTabSymbolAuch()
    {
        var bild = Seite.GetByTestId("Hauptfenster.Bereichsbild");
        await Expect(bild).ToHaveCountAsync(0);

        await Seite.GetByTestId("Navigation.Mannschaften").ClickAsync();
        await Expect(bild).ToHaveAttributeAsync("data-status", "bereich-mannschaften");
        await Seite.GetByTestId("Navigation.Regelwerke").ClickAsync();
        await Expect(bild).ToHaveAttributeAsync("data-status", "bereich-regelwerke");

        var symbol = await Seite.Locator("link[rel='icon']").GetAttributeAsync("href");
        foreach (var pfad in new[] { "bereiche/bereich-regelwerke.jpg", symbol! })
        {
            var antwort = await Seite.APIRequest.GetAsync(new Uri(new Uri(Seite.Url), pfad).ToString());
            Assert.True(antwort.Ok, $"{pfad}: {antwort.Status}");
            Assert.True((await antwort.BodyAsync()).Length > 1000, $"{pfad}: leer");
        }
    }

    /// <summary>Die breiteste Befehlsleiste (Spielplan) passt bei 1920 px in eine Zeile, sonst rollte die Seite (#811).
    /// Deshalb liegt der Farbmodus im Menü und nicht im Kopf.</summary>
    [Fact]
    public async Task Spielplan_Bei1920_HatDerKopfEineZeile()
    {
        await Seite.SetViewportSizeAsync(1920, 1080);
        await Seite.GetByTestId("Navigation.Turnierdurchfuehrung").ClickAsync();
        await Seite.GetByRole(AriaRole.Tab, new() { Name = "Spielplan" }).ClickAsync();
        await Expect(Seite.GetByRole(AriaRole.Button, new() { Name = "Platzhalter-Vorschau" })).ToBeVisibleAsync();

        var zeilen = await Seite.GetByTestId("Hauptfenster.Befehlsleiste").EvaluateAsync<int>(
            "kopf => new Set([...kopf.querySelectorAll('button')].map(k => Math.round(k.getBoundingClientRect().top))).size");

        Assert.Equal(1, zeilen);
    }

    [Fact]
    public async Task MenueEintragRegelwerke_ZeigtDieSeiteMitListeUndFormular()
    {
        await Seite.GetByTestId("Navigation.Regelwerke").ClickAsync();

        await Expect(Seite.GetByTestId("Regelwerke.Formular")).ToBeVisibleAsync();
        await Expect(Seite.GetByTestId("Regelwerke.Anzahl")).ToBeVisibleAsync();
        await Expect(Seite.GetByTestId("Hauptfenster.Fehler")).ToHaveCountAsync(0);
    }
}
