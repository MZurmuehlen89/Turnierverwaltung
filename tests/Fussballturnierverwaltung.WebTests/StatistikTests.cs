using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Reiter „Statistik“ im Browser (#806, K1, K4, K5, K8, K9): die Verdrahtung der Auswertungen, des
/// Verlaufsdiagramms mit seiner Tabelle, der Sprünge und der schmalen Ansicht. Die Zustände und Werte einzeln prüfen die
/// bUnit-Tests; die Sprünge aus Tabelle und zurück in den Spielplan stehen in <see cref="SpielplanTests"/>.</summary>
public sealed class StatistikTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string LIGA = "Liga";
    private const int TEAMS = 8;
    private const int SPIELE = TEAMS * (TEAMS - 1);

    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _turniere = null!;
    private AuslosungSeite _auslosung = null!;
    private SpielplanSeite _spielplan = null!;
    private StatistikSeite _statistik = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _turniere = new TurniereSeite(Seite);
        _auslosung = new AuslosungSeite(Seite);
        _spielplan = new SpielplanSeite(Seite);
        _statistik = new StatistikSeite(Seite);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Auswertungen_UndImTabellenverlaufStimmtDasDiagrammMitDerTabelle()
    {
        await LigaSpielenAsync();
        await _statistik.OeffnenAsync();
        await Expect(_statistik.Titel).ToHaveTextAsync("Gesamt");
        await Expect(_statistik.Zeilen).ToHaveCountAsync(TEAMS);

        await Expect(_statistik.Auswertungen).ToHaveCountAsync(13);
        // Je Bereichsart eine (Kennzahlen, andere Rangliste); die Werte aller 13 prüfen die bUnit-Tests
        await _statistik.AuswertungWaehlenAsync("Turnier");
        await Expect(Seite.GetByTestId("Statistik.Kachel").First).ToBeVisibleAsync();
        await _statistik.AuswertungWaehlenAsync("Fairplay");
        await Expect(_statistik.Zeilen).ToHaveCountAsync(TEAMS);
        await Expect(_statistik.Fehler).ToHaveCountAsync(0);

        await _statistik.AuswertungWaehlenAsync("Tabellenverlauf");
        await Expect(_statistik.Stand).ToHaveTextAsync("aktueller Stand");

        // Wie in WinUI ist beim Öffnen der Erste hervorgehoben
        await Expect(_statistik.Hervorhebungen).ToHaveCountAsync(1);

        // Die Linie liegt über der Spieltag-Spalte und hat Vorrang: Sie hebt hervor, ohne den Spieltag zu wählen
        var ueberLinie = await _statistik.LinienklickAsync();
        await Expect(_statistik.Hervorhebungen).ToHaveCountAsync(2);
        await Expect(_statistik.Hervorhebungen.Last).ToContainTextAsync(ueberLinie);
        await Expect(_statistik.GewaehlteSpalten).ToHaveCountAsync(0);

        // Ohne Maus: eine dritte über das Auswahlfeld
        await _statistik.Hervorheben.SelectOptionAsync(new SelectOptionValue { Index = 1 });
        await Expect(_statistik.Hervorhebungen).ToHaveCountAsync(3);

        await _statistik.SpaltenklickAsync(3);
        await Expect(_statistik.Spalte(3)).ToHaveAttributeAsync("data-status", "gewaehlt");
        await Expect(_statistik.Stand).ToHaveTextAsync("nach dem 3. Spieltag");
        await Expect(Seite.GetByTestId("Tabelle.Zeile").Locator("td:nth-child(3)"))
            .ToHaveTextAsync(Enumerable.Repeat("3", TEAMS).ToArray());
        var tabelle = new Dictionary<string, string>();
        foreach (var zeile in await Seite.GetByTestId("Tabelle.Zeile").AllAsync())
            tabelle[await zeile.GetByTestId("Tabelle.Mannschaft").InnerTextAsync()] =
                (await zeile.Locator(".pt-rang").InnerTextAsync()).Trim();
        var diagramm = await _statistik.PlaetzeImDiagrammAsync(3);
        diagramm.Should().HaveCount(3).And.BeSubsetOf(tabelle, "der Punkt im Diagramm steht auf dem Platz der Tabelle");
    }

    [Fact]
    public async Task Mannschaftsseite_OeffnetDenVerlauf_UndSchmalRolltNurDerInhaltDerKarten()
    {
        await LigaSpielenAsync();
        await _statistik.OeffnenAsync();
        var mannschaft = await _statistik.Zeilen.First.GetByTestId("Statistik.Mannschaft").InnerTextAsync();

        await _statistik.AuswertungWaehlenAsync("Mannschaft");
        await _statistik.Mannschaftswahl.FillAsync(mannschaft);
        await _statistik.Mannschaftswahl.PressAsync("Enter");
        await Expect(_statistik.Kopf).ToContainTextAsync(mannschaft);
        await _statistik.VerlaufOeffnen.ClickAsync();
        await Expect(_statistik.Titel).ToHaveTextAsync("Tabellenverlauf");
        await Expect(_statistik.Titel).ToBeFocusedAsync();
        await Expect(_statistik.Hervorhebungen).ToContainTextAsync(mannschaft);
        await Expect(Seite.Locator(".verlauf-name")).ToHaveTextAsync(mannschaft);

        await Seite.SetViewportSizeAsync(390, 844);
        await Expect(_statistik.Auswertungen.First).ToBeHiddenAsync();
        await Expect(_statistik.Auswertungswahl).ToBeVisibleAsync();
        // 14 Spieltage passen nicht: Das Diagramm rollt in seiner Karte, die Namen am Rand entfallen
        await Expect(Seite.Locator(".verlauf-name")).ToHaveCountAsync(0);
        (await StatistikSeite.UeberstandAsync(_statistik.Diagramm)).Should().BePositive();
        (await _statistik.SeitenUeberstandAsync()).Should().Be(0);

        await _statistik.Auswertungswahl.SelectOptionAsync(new SelectOptionValue { Label = "Gesamt" });
        await Expect(_statistik.Zeilen).ToHaveCountAsync(TEAMS);
        (await StatistikSeite.UeberstandAsync(Seite.Locator(".statistik-inhalt .tabellen-rahmen"))).Should().BePositive();
        (await _statistik.SeitenUeberstandAsync()).Should().Be(0);
    }

    /// <summary>Liga mit acht Teams und Rückspielen, ausgelost und ganz simuliert, im Spielplan geöffnet.</summary>
    private async Task LigaSpielenAsync()
    {
        var turnier = await _turniere.TurnierMitEinerRundeAnlegenAsync(LIGA, TEAMS, 1);
        await Seite.GetByTestId("Runden.MitRueckspiel").CheckAsync();
        await _turniere.SpeichernAsync();
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);
        await _auslosung.RundeAuslosenAsync(LIGA, TEAMS);
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(LIGA);
        await Seite.GetByTestId("Befehlsleiste.Simulieren").ClickAsync();
        await Seite.GetByTestId("Befehlsleiste.SimulierenRunde").ClickAsync();
        await Expect(_spielplan.Ergebnisse.First).Not.ToHaveTextAsync("-:-",
            new LocatorAssertionsToHaveTextOptions { Timeout = 20_000 });
        await _spielplan.BereitAsync();
        await _spielplan.Spieltag.SelectOptionAsync(new SelectOptionValue { Label = "Alle Spieltage" });
        await Expect(_spielplan.Spalte("Status")).ToHaveTextAsync(Enumerable.Repeat("Fertig", SPIELE).ToArray());
    }
}
