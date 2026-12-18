using FluentAssertions;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>„Aus Vorlage erstellen“ im Browser (#799, K5): das neue Turnier ist gewählt, Runden, Regelwerke je Runde und
/// Übergangsregeln sind aus der Vorlage übernommen. Die Zustände des Dialogs prüfen die bUnit-Tests.</summary>
public sealed class AusVorlageTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _seite = null!;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _seite = new TurniereSeite(_sitzung.Seite);
        await _seite.OeffnenAsync();
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Erstellen_WaehltDasTurnier_UndUebernimmtRundenUndRegeln()
    {
        var name = TurniereSeite.EindeutigerName();

        await _seite.AusVorlageAnlegenAsync(name, TurniereSeite.VORLAGE, TurniereSeite.VARIANTE);

        await Expect(_seite.Zeile(name)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(_seite.Feld("Saison")).ToHaveValueAsync("2027");
        var vorlage = await RundenAsync(TurniereSeite.VORLAGE, TurniereSeite.VARIANTE);
        vorlage.Should().NotBeEmpty();
        (await RundenAsync(name, TurniereSeite.VARIANTE)).Should().Equal(vorlage);
    }

    /// <summary>Je Runde eine Zeile aus Name, Regelwerk und Zahl der ausgehenden Übergangsregeln.</summary>
    private Task<IReadOnlyList<string>> RundenAsync(string turnier, string variante) => server.Datenbank.SpalteLesenAsync(
        """
        SELECT CONCAT(r."Name", ' | ', r."RegelwerkId", ' | ',
                      (SELECT COUNT(*) FROM "Uebergangsregeln" u WHERE u."QuellRundeId" = r."Id"))
        FROM "TurnierRunden" r JOIN "TurnierInstanzen" i ON i."Id" = r."TurnierInstanzId"
        WHERE i."Name" = @n AND i."Variante" = @v ORDER BY r."Reihenfolge"
        """, ("n", turnier), ("v", variante));
}
