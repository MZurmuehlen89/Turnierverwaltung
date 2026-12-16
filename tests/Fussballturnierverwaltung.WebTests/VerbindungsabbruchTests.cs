using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Verbindungsabbruch (#796, K3 c = #611 K3): Schließt der Server den WebSocket unter <c>/_blazor</c>, sperrt die
/// Anzeige „Verbindung“ die Seite modal. Nach der Wiederverbindung ist sie weg, und die getippte Eingabe steht noch im
/// Feld. Der Abbruch wird im Browser nachgestellt (<c>RouteWebSocket</c>): Der Server-Prozess bleibt, die Sitzung dort
/// besteht weiter (Blazor hält sie einige Minuten), die Wiederverbindung gelingt also – und andere Tests werden nicht
/// gestört.</summary>
public sealed class VerbindungsabbruchTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    /// <summary>Im Websocket-Kanal: Die erste Verbindung läuft durch und wird vom Test geschlossen, weitere Versuche
    /// scheitern, bis der Test sie freigibt. So bleibt die Anzeige lange genug sichtbar, um sie zu prüfen.</summary>
    private sealed class Abbruch
    {
        private readonly TaskCompletionSource<IWebSocketRoute> _ersteVerbindung =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _verbindungen;

        public volatile bool WiederverbindenErlaubt;

        public Task<IWebSocketRoute> Erste => _ersteVerbindung.Task;

        /// <summary>Handler von <c>RouteWebSocketAsync</c> (ein <c>Action</c>: Das Schließen läuft ohne Abwarten).</summary>
        public void Behandeln(IWebSocketRoute seite)
        {
            if (Interlocked.Increment(ref _verbindungen) == 1)
            {
                seite.ConnectToServer();
                _ersteVerbindung.TrySetResult(seite);
            }
            else if (WiederverbindenErlaubt) seite.ConnectToServer();
            else _ = seite.CloseAsync(new WebSocketRouteCloseOptions { Code = 4000, Reason = "Test: Server nicht erreichbar" });
        }
    }

    private readonly Abbruch _abbruch = new();
    private BrowserSitzung _sitzung = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync() =>
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser, vorbereitung:
            seite => seite.RouteWebSocketAsync("**/_blazor**", _abbruch.Behandeln));

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task WebSocketVomServerGeschlossen_ZeigtVerbindungModal_NachWiederverbindungWegUndEingabeBleibt()
    {
        var regelwerke = new RegelwerkeSeite(Seite);
        await regelwerke.OeffnenAsync();
        var name = RegelwerkeSeite.EindeutigerName();
        await regelwerke.NeuMitNamenAsync(name);
        var verbindung = Seite.GetByTestId("Verbindung");
        await Expect(verbindung).ToBeHiddenAsync();

        // Der Server schließt die Verbindung
        var erste = await _abbruch.Erste.WaitAsync(TimeSpan.FromSeconds(10));
        await erste.CloseAsync(new WebSocketRouteCloseOptions { Code = 4000, Reason = "Test: Server beendet die Verbindung" });

        await Expect(verbindung).ToBeVisibleAsync();
        await Expect(verbindung).ToContainTextAsync("Verbindung zum Server unterbrochen.");

        // Wiederverbindung erlauben: Die Anzeige verschwindet, die Eingabe steht noch im Feld
        _abbruch.WiederverbindenErlaubt = true;
        await Expect(verbindung).ToBeHiddenAsync();
        await Expect(regelwerke.Name).ToHaveValueAsync(name);
        await Expect(regelwerke.UngespeichertAnzeige).ToBeVisibleAsync();

        // Und die Sitzung am Server lebt: Eine weitere Eingabe kommt dort an
        await regelwerke.Name.FillAsync(name + " 2");
        await Expect(regelwerke.Speichern).ToBeEnabledAsync();
        await Expect(Seite.GetByTestId("Hauptfenster.Fehler")).ToHaveCountAsync(0);
    }
}
