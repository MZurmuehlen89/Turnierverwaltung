using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Spielplan im Browser (#803, K1 und K6): die Verdrahtung von Reiter, Runden, Spieltagen und
/// Mannschaftsauswahl an einer ausgelosten Gruppenphase. Die Zustände einzeln prüfen die bUnit-Tests.</summary>
public sealed class SpielplanTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string GRUPPENPHASE = TurniereSeite.GRUPPENPHASE;
    private const string RANGLISTE = "UEFA-Klub-Koeffizient (Kassies)";

    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _turniere = null!;
    private AuslosungSeite _auslosung = null!;
    private SpielplanSeite _spielplan = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _turniere = new TurniereSeite(Seite);
        _auslosung = new AuslosungSeite(Seite);
        _spielplan = new SpielplanSeite(Seite);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Gruppenphase_VorUndNachDerAuslosung_Spieltage_Mannschaft()
    {
        var turnier = await _turniere.GruppenturnierAnlegenAsync();
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);

        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(GRUPPENPHASE);
        await Expect(_spielplan.Hinweis).ToHaveTextAsync("In dieser Runde gibt es noch keine Spiele.");

        await AuslosenAsync();
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(GRUPPENPHASE);
        await Expect(_spielplan.Zeilen).ToHaveCountAsync(4);
        await Expect(_spielplan.Gruppenkoepfe).ToHaveTextAsync(["Gruppe A", "Gruppe B"]);
        await Expect(_spielplan.Spalte("Kennung")).ToHaveTextAsync(["ST 1", "ST 1", "ST 1", "ST 1"]);
        await Expect(_spielplan.SpieltagZurueck).ToBeDisabledAsync();

        await _spielplan.SpieltagVor.ClickAsync();
        await Expect(_spielplan.Spalte("Kennung")).ToHaveTextAsync(["ST 2", "ST 2", "ST 2", "ST 2"]);
        await _spielplan.Spieltag.SelectOptionAsync(new SelectOptionValue { Label = "Alle Spieltage" });
        await Expect(_spielplan.Zeilen).ToHaveCountAsync(12);

        var mannschaft = await _spielplan.Spalte("Heim").First.InnerTextAsync();
        await _spielplan.Mannschaft.FillAsync(mannschaft);
        await _spielplan.Mannschaft.PressAsync("Enter");
        await Expect(_spielplan.Kopfzeile).ToContainTextAsync($"{mannschaft} · 3 Spiel(e)");
        await Expect(_spielplan.Zeilen).ToHaveCountAsync(3);
        await Expect(_spielplan.Spalte("Runde").First).ToContainTextAsync(GRUPPENPHASE);

        await _spielplan.Mannschaft.FillAsync("");
        await _spielplan.Mannschaft.PressAsync("Tab");
        await Expect(_spielplan.Kopfzeile).ToContainTextAsync($"SPIELE · {GRUPPENPHASE}");
    }

    private async Task AuslosenAsync()
    {
        await Seite.GetByTestId("Turnierdurchfuehrung.Reiter.Auslosung").ClickAsync();
        // Erst wenn die Befehlsleiste zum Reiter passt, gehört „Neu“ zur Auslosung
        await Expect(_auslosung.Befehl("Toepfe")).ToBeVisibleAsync();
        await _auslosung.BereitAsync();
        await _auslosung.AnlegenAsync(GRUPPENPHASE, "Los 1", "Nach Töpfen");
        await _auslosung.RanglisteWaehlenAsync(RANGLISTE);
        await _auslosung.AutomatischBefuellenAsync();
        await _auslosung.DurchfuehrenAsync();
    }
}
