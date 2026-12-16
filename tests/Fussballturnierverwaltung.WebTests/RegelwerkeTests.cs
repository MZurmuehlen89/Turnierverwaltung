using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Regelwerke-Pilot (#796, K5): ein Regelwerk anlegen (mit Feldfehler bei leerem Namen), speichern, nach dem
/// Neuladen wiederfinden und löschen. Die Datenbank wird über <c>TestDatenbank</c> mitgeprüft, denn nur sie zeigt, dass
/// wirklich gespeichert und gelöscht wurde. Der Seed legt Regelwerke an: Anzahlen nur relativ zum Wert davor.</summary>
public sealed class RegelwerkeTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private BrowserSitzung _sitzung = null!;
    private RegelwerkeSeite _seite = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _seite = new RegelwerkeSeite(_sitzung.Seite);
        await _seite.OeffnenAsync();
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task LeererName_ZeigtFeldfehlerUndSperrtSpeichern()
    {
        await _seite.Neu.ClickAsync();
        await _seite.Name.FillAsync("x");
        await _seite.Name.FillAsync("");

        await Expect(_seite.Name).ToHaveAttributeAsync("aria-invalid", "true");
        var fehlerId = await _seite.Name.GetAttributeAsync("aria-describedby");
        await Expect(Seite.Locator($"#{fehlerId}")).ToHaveTextAsync("Regelwerk-Name darf nicht leer sein.");
        await Expect(_seite.Speichern).ToBeDisabledAsync();
    }

    [Fact]
    public async Task Anlegen_Speichern_NachNeuladenFinden_Loeschen()
    {
        var name = RegelwerkeSeite.EindeutigerName();
        var vorher = await _seite.AnzahlLesenAsync();

        // Anlegen und speichern
        await _seite.NeuMitNamenAsync(name);
        await _seite.Speichern.ClickAsync();
        await Expect(_seite.Eintrag(name)).ToBeVisibleAsync();
        await Expect(_seite.UngespeichertAnzeige).ToHaveCountAsync(0);
        (await _seite.AnzahlLesenAsync()).Should().Be(vorher + 1);
        (await server.Datenbank.WertLesenAsync<long>("SELECT COUNT(*) FROM \"Regelwerke\" WHERE \"Name\" = @name",
            ("name", name))).Should().Be(1, "gespeichert heißt: in der Datenbank");

        // Nach dem Neuladen der Seite ist es noch da (neue Blazor-Sitzung, Daten aus der Datenbank)
        await Seite.ReloadAsync();
        await Expect(Seite.GetByTestId("Hauptfenster")).ToBeVisibleAsync();
        await _seite.OeffnenAsync();
        await Expect(_seite.Eintrag(name)).ToBeVisibleAsync();

        // Löschen mit Rückfrage
        await _seite.Eintrag(name).ClickAsync();
        await _seite.Loeschen.ClickAsync();
        await Seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(_seite.Eintrag(name)).ToHaveCountAsync(0);
        (await server.Datenbank.WertLesenAsync<long>("SELECT COUNT(*) FROM \"Regelwerke\" WHERE \"Name\" = @name",
            ("name", name))).Should().Be(0, "gelöscht heißt: nicht mehr in der Datenbank");
        (await _seite.AnzahlLesenAsync()).Should().Be(vorher);
    }
}
