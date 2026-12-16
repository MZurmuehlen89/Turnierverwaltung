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
    public async Task MenueEintragRegelwerke_ZeigtDieSeiteMitListeUndFormular()
    {
        await Seite.GetByTestId("Navigation.Regelwerke").ClickAsync();

        await Expect(Seite.GetByTestId("Regelwerke.Formular")).ToBeVisibleAsync();
        await Expect(Seite.GetByTestId("Regelwerke.Anzahl")).ToBeVisibleAsync();
        await Expect(Seite.GetByTestId("Hauptfenster.Fehler")).ToHaveCountAsync(0);
    }
}
