using System.Collections.Concurrent;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Die Schrift wird mit ausgeliefert (#810): Menü, Kopf und Formular stehen in Roboto, und die Seite fragt
/// dafür keinen fremden Host an.</summary>
public sealed class SchriftTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private readonly ConcurrentQueue<string> _anfragen = new();   // Ereignisse kommen während der Prüfung weiter
    private BrowserSitzung _sitzung = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync() => _sitzung = await BrowserSitzung.OeffnenAsync(server, browser,
        vorbereitung: seite =>
        {
            seite.Request += (_, anfrage) => _anfragen.Enqueue(anfrage.Url);
            seite.WebSocket += (_, socket) => _anfragen.Enqueue(socket.Url);
            return Task.CompletedTask;
        });

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Regelwerke_StehenInRoboto_UndKeineAnfrageGehtAnEinenFremdenHost()
    {
        await Seite.GetByTestId("Navigation.Regelwerke").ClickAsync();
        await Seite.GetByTestId("Befehlsleiste.Neu").ClickAsync();   // erst dann stehen Felder im Formular
        await Expect(Seite.GetByTestId("Regelwerke.Formular").Locator("input").First).ToBeVisibleAsync();
        await Expect(Seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");

        // Die berechnete Schrift allein belegt nichts: Sie nennt Roboto auch dann, wenn die Datei fehlt
        var geladen = await Seite.EvaluateAsync<int>(
            "async () => { await document.fonts.ready; return [...document.fonts].filter(f => f.family.replace(/\"/g, '') === 'Roboto' && f.status === 'loaded').length; }");
        Assert.True(geladen > 0, "Keine Roboto-Datei geladen.");

        // Knöpfe und Eingaben haben im Browser eine eigene Schrift, falls keine Regel sie erben lässt: einzeln prüfen
        var andere = await Seite.EvaluateAsync<string[]>(
            "() => [...document.querySelectorAll('.menue-titel, .menue button, h1, h2, h3, input, select, textarea, button, label')]"
            + ".filter(e => !getComputedStyle(e).fontFamily.startsWith('Roboto'))"
            + ".map(e => e.tagName + '.' + e.className + ': ' + getComputedStyle(e).fontFamily)");
        Assert.Empty(andere);

        Assert.Contains(_anfragen, a => a.EndsWith(".woff2", StringComparison.Ordinal));
        Assert.All(_anfragen, a => Assert.Equal(server.Adresse.Authority, new Uri(a).Authority));
    }
}
