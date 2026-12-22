using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Reiter „Simulation“ im Browser (#805, K2, K3, K5): Sprünge aus dem Spielplan, Rückfrage, Löschen. Die
/// Zustände einzeln prüfen die bUnit-Tests.</summary>
public sealed class SimulationTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string KO_RUNDE = "K.o.-Runde";
    private const string RANGLISTE = "UEFA-Klub-Koeffizient (Kassies)";

    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _turniere = null!;
    private AuslosungSeite _auslosung = null!;
    private SpielplanSeite _spielplan = null!;
    private SimulationSeite _simulation = null!;
    private TurnierbaumSeite _baum = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _turniere = new TurniereSeite(Seite);
        _auslosung = new AuslosungSeite(Seite);
        _spielplan = new SpielplanSeite(Seite);
        _simulation = new SimulationSeite(Seite);
        _baum = new TurnierbaumSeite(Seite);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Sprung_AusMenueUndBefehlsleiste_ZeigtGenauDasSpiel_AnsehenSimuliertNicht()
    {
        var turnier = await KoTurnierAsync();
        var heim = await _spielplan.Spalte("Heim").AllInnerTextsAsync();

        await _spielplan.ZeilenMenue(0).ClickAsync();
        await _spielplan.Menueeintrag("Ausführlich simulieren …").ClickAsync();
        await _simulation.SprungAngekommenAsync();
        await Expect(_simulation.Kopf("HeimName")).ToHaveTextAsync(heim[0]);
        var stand = await _simulation.Kopf("Score").InnerTextAsync();
        await BerichtStimmigAsync();
        var gespeichert = await ErgebnisseAsync(turnier);
        gespeichert.Should().ContainSingle();

        await SpielplanAsync();
        await _spielplan.Zeilen.First.ClickAsync();
        await Seite.GetByTestId("Befehlsleiste.SpielverlaufAnsehen").ClickAsync();
        await _simulation.SprungAngekommenAsync();
        await Expect(_simulation.Kopf("Score")).ToHaveTextAsync(stand);
        (await ErgebnisseAsync(turnier)).Should().Equal(gespeichert, "Ansehen simuliert nicht neu");
    }

    [Fact]
    public async Task Sprung_AusDerBaumkarte_ZeigtGenauDasSpiel()
    {
        await Seite.SetViewportSizeAsync(1920, 1080);
        await new TurnierbaumTurniere(Seite).MiniTurnierMitHalbfinaleAsync();
        var heim = await _spielplan.Spalte("Heim").AllInnerTextsAsync();

        await _baum.LinkeKarten.Nth(1).ClickAsync(new LocatorClickOptions { Button = MouseButton.Right });
        await _baum.Menueeintrag("Ausführlich simulieren …").ClickAsync();

        await _simulation.SprungAngekommenAsync();
        await Expect(_simulation.Kopf("HeimName")).ToHaveTextAsync(heim[1]);
    }

    [Fact]
    public async Task Rueckfrage_AbgelehntBleibtDasErgebnis_BestaetigtGiltDasNeue_LoeschenZeigtDieVorschau()
    {
        var turnier = await KoTurnierAsync();
        await _spielplan.ErgebnisAsync(0, 9, 0);
        var dialog = _auslosung.Dialog;

        // Die Rückfrage kommt, während der Reiter noch lädt; danach ist alles wieder frei
        await _spielplan.ZeilenMenue(0).ClickAsync();
        await _spielplan.Menueeintrag("Ausführlich simulieren …").ClickAsync();
        await Expect(dialog).ToContainTextAsync("Neu simulieren und überschreiben?");
        await Seite.GetByTestId("Dialog.Schliessen").ClickAsync();
        await Expect(dialog).ToHaveCountAsync(0);
        await Expect(_simulation.Kopf("Score")).ToHaveTextAsync("9:0");
        await _simulation.SprungAngekommenAsync();
        await _auslosung.BereitAsync();

        await Seite.GetByTestId("Befehlsleiste.TurnierspielSimulieren").ClickAsync();
        await Seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(_simulation.Kopf("Score")).Not.ToHaveTextAsync("9:0");
        var stand = await _simulation.Kopf("Score").InnerTextAsync();

        await SpielplanAsync();
        await Expect(_spielplan.Ergebnisse.First).ToContainTextAsync(stand);

        await _simulation.Reiter.ClickAsync();
        await _auslosung.BereitAsync();
        await Seite.GetByTestId("Befehlsleiste.Loeschen").ClickAsync();
        await Expect(_simulation.Vorschau).ToBeVisibleAsync();
        await Expect(_simulation.Karte).ToHaveCountAsync(0);
        (await ErgebnisseAsync(turnier)).Should().BeEmpty();
    }

    // ── Aufbau und Prüfungen ──────────────────────────────────────────────

    // Die Tore der Zeitleiste ergeben den Stand, der Zeitstrahl zeigt je Seite dieselben Ereignisse.
    private async Task BerichtStimmigAsync()
    {
        var elfmeter = await _simulation.Karte.Locator(".trenner-elfmeter").CountAsync() > 0;
        string[] tore = elfmeter ? ["Elfmeter verwandelt"] : ["Tor", "Golden Goal", "Silver Goal", "Elfmeter verwandelt"];
        string[] nichtImZeitstrahl = ["Elfmeter verwandelt", "Elfmeter verschossen", "Taktikwechsel"];
        var summen = new List<int>();
        foreach (var mannschaft in new[] { "Heim", "Auswaerts" })
        {
            var ereignisse = await _simulation.EreignisseAsync(mannschaft);
            summen.Add(ereignisse.Count(tore.Contains));
            (await _simulation.MarkerAsync(mannschaft)).Should()
                .BeEquivalentTo(ereignisse.Where(e => !nichtImZeitstrahl.Contains(e)));
        }
        (await _simulation.Kopf("Score").InnerTextAsync()).Should().Be($"{summen[0]}:{summen[1]}");
    }

    private async Task<string> KoTurnierAsync()
    {
        var turnier = await _turniere.TurnierMitEinerRundeAnlegenAsync(KO_RUNDE, 4, 2);
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);
        // Erst wenn die Befehlsleiste zum Reiter passt, gehört „Neu“ zur Auslosung
        await Expect(_auslosung.Befehl("Toepfe")).ToBeVisibleAsync();
        await _auslosung.AnlegenAsync(KO_RUNDE, "Los 1", "Nach Töpfen");
        await _auslosung.RanglisteWaehlenAsync(RANGLISTE);
        await _auslosung.AutomatischBefuellenAsync();
        await Expect(_auslosung.Zuweisung).ToContainTextAsync("Alle 4 Teams zugewiesen");
        await _auslosung.DurchfuehrenAsync();
        await SpielplanAsync();
        return turnier;
    }

    private async Task SpielplanAsync()
    {
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(KO_RUNDE);
    }

    /// <summary>Je gespeichertes Ergebnis: Id und Stand nach 90 Minuten.</summary>
    private Task<IReadOnlyList<string>> ErgebnisseAsync(string turnier) => server.Datenbank.SpalteLesenAsync(
        """
        SELECT CONCAT(e."Id", ' ', e."HeimToreRegulaer", ':', e."AuswaertsToreRegulaer")
        FROM "SpielErgebnisse" e JOIN "Spiele" s ON s."Id" = e."SpielId"
        JOIN "TurnierRunden" r ON r."Id" = s."TurnierRundeId" JOIN "TurnierInstanzen" i ON i."Id" = r."TurnierInstanzId"
        WHERE i."Name" = @n ORDER BY s."Spielnummer"
        """, ("n", turnier));
}
