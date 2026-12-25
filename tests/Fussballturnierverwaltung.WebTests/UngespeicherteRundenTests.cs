using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Ungespeicherte Runden, während der Turnierkopf offen ist (#820): Speichern im Kopf lässt sie stehen, Turnier- und
/// Menüwechsel fragen nach. Alle Antworten und Anlässe prüft <c>TurnierlisteViewModelTests</c>.</summary>
public sealed class UngespeicherteRundenTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string RUNDE = "Gruppenphase";
    private const string FRAGE = "Es gibt ungespeicherte Änderungen im Reiter „Runden“. Speichern, Verwerfen oder Abbrechen?";

    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _turniere = null!;
    private RundenReiter _runden = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _turniere = new TurniereSeite(Seite);
        _runden = new RundenReiter(Seite);
        await _turniere.OeffnenAsync();
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task KopfSpeichern_BehaeltDieRunde_TurnierUndMenuewechselFragen()
    {
        var anderes = TurniereSeite.EindeutigerName();
        await _turniere.AnlegenAsync(anderes);
        var name = TurniereSeite.EindeutigerName();
        await _runden.TurnierAnlegenAsync(name, 8);
        await _runden.AnlegenAsync(RUNDE, "Gruppenphase", 8, 4, gruppen: 2);

        // Speichern im Turnierkopf: ohne Rückfrage, die Runde bleibt ungespeichert stehen
        await Seite.GetByTestId("Turniere.Reiter.Turnierkopf").ClickAsync();
        await _turniere.Feld("Variante").FillAsync("geändert");
        // „Ungespeichert“ bleibt wegen der Runde stehen; gespeichert ist der Kopf, wenn kein Vorgang mehr läuft
        await _turniere.Speichern.ClickAsync();
        await Expect(_turniere.Speichern).ToBeDisabledAsync();
        await Expect(Seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
        await _runden.OeffnenAsync();
        await Expect(_runden.Namen).ToHaveTextAsync([RUNDE]);
        await Expect(_runden.Speichern).ToBeEnabledAsync();
        await Expect(Seite.Locator("[data-testid='Hauptfenster.Befehlsleiste'][data-status='Ungespeichert']")).ToBeVisibleAsync();

        // Turnierwechsel: Abbrechen bleibt beim Turnier
        await Seite.GetByTestId("Turniere.Reiter.Turnierkopf").ClickAsync();
        await Expect(Seite.Locator("[data-testid='Hauptfenster.Befehlsleiste'][data-status='Ungespeichert']")).ToBeVisibleAsync();
        await _turniere.Zeile(anderes).ClickAsync();
        await Expect(Seite.GetByText(FRAGE)).ToBeVisibleAsync();
        await Seite.GetByTestId("Dialog.Schliessen").ClickAsync();
        await Expect(Seite.GetByTestId("Dialog")).ToHaveCountAsync(0);
        await Expect(_turniere.Feld("Name")).ToHaveValueAsync(name);
        await Expect(_turniere.Zeile(name)).ToHaveAttributeAsync("aria-selected", "true");

        // Menüwechsel vom Turnierkopf aus: Speichern sichert die Runde
        await Seite.GetByTestId("Navigation.Mannschaften").ClickAsync();
        await Expect(Seite.GetByText(FRAGE)).ToBeVisibleAsync();
        await Seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(Seite.GetByTestId("Mannschaften.Formular")).ToBeVisibleAsync();
        await _turniere.OeffnenAsync();
        await _turniere.AuswaehlenAsync(name);
        await _runden.OeffnenAsync();
        await Expect(_runden.Namen).ToHaveTextAsync([RUNDE]);
    }
}
