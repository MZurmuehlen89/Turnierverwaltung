using FluentAssertions;
using Microsoft.Playwright;
using static Fussballturnierverwaltung.WebTests.TurnierbaumTurniere;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Bedienung am Stück (#808, K2), Gegenstück zur FlaUI-Klasse <c>TurnierAblaufTests</c>: Turnier aus Vorlage
/// anlegen, Runde für Runde auslosen und simulieren, bis der Turniersieger feststeht. Die Fachinvarianten prüft
/// <c>GruppenUndKoAblaufTests</c> als Unit-Test.</summary>
public sealed class TurnierAblaufTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    // 2 Gruppen zu 4 (12 Spiele), 2 Halbfinals, Spiel um Platz 3, Finale
    private const int SPIELE_GESAMT = 16;

    private BrowserSitzung _sitzung = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        await Seite.SetViewportSizeAsync(1920, 1080);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task MiniTurnier_VomAnlegenBisZumSieger_OhneFehler()
    {
        var turniere = new TurnierbaumTurniere(Seite);
        var baum = new TurnierbaumSeite(Seite);
        var spielplan = new SpielplanSeite(Seite);

        var name = await turniere.MiniTurnierMitHalbfinaleAsync();
        await turniere.BisZumFinaleAsync();
        // Das Spiel um Platz 3 lost der Aufbau nur aus: erst spielen, dann zurück zum Finale
        await spielplan.RundeWaehlenAsync(PLATZ_DREI);
        await turniere.RundeSimulierenAsync();
        await spielplan.RundeWaehlenAsync(FINALE);
        var finalisten = new[]
        {
            (await spielplan.Spalte("Heim").InnerTextAsync()).Trim(),
            (await spielplan.Spalte("Auswaerts").InnerTextAsync()).Trim(),
        };
        await turniere.RundeSimulierenAsync();

        // Die Rundenwahl blättert den Baum nicht: zum Fenster mit dem Finale
        await baum.Element("NaechsteRunde").ClickAsync();
        await Expect(baum.Turniersieger).ToBeVisibleAsync();
        var sieger = (await baum.Turniersieger.InnerTextAsync()).Trim();
        finalisten.Should().Contain(sieger);
        await baum.GesamtuebersichtAsync();
        await Expect(baum.Karten).ToHaveCountAsync(4);
        await Expect(baum.Turniersieger).ToHaveTextAsync(sieger);
        await Expect(Seite.GetByTestId("Hauptfenster.Fehler")).ToHaveCountAsync(0);

        var gespielt = await server.Datenbank.WertLesenAsync<long>(
            "SELECT COUNT(*) FROM \"SpielErgebnisse\" e JOIN \"Spiele\" s ON s.\"Id\" = e.\"SpielId\" " +
            "JOIN \"TurnierInstanzen\" t ON t.\"Id\" = s.\"TurnierInstanzId\" WHERE t.\"Name\" = @name", ("name", name));
        gespielt.Should().Be(SPIELE_GESAMT);
    }
}
