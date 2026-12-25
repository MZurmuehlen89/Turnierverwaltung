using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Reiter „Vorbelegung“ im Browser (#800, K3, K4, K6, K8), die Abläufe von <c>VorbelegungVonHandTests</c>:
/// Ziehen mit echter Maus, Abschließen mit Datenbankprüfung und die Rückfragen. Die Regeln des Platzierens prüfen die
/// ViewModel-Tests.</summary>
public sealed class VorbelegungTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string GRUPPENPHASE = "Gruppenphase";
    private const string HALBFINALE = "Halbfinale";
    private const string FINALE = "Finale";

    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _turniere = null!;
    private RundenReiter _runden = null!;
    private VorbelegungReiter _vorbelegung = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "v");
        _turniere = new TurniereSeite(Seite);
        _runden = new RundenReiter(Seite);
        _vorbelegung = new VorbelegungReiter(Seite);
        await _turniere.OeffnenAsync();
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task VonHand_SetzenEntfernenAbschliessenZuruecksetzen()
    {
        var name = await TurnierAnlegenAsync();
        await _vorbelegung.OeffnenAsync();
        await _vorbelegung.RundeWaehlenAsync(HALBFINALE);
        await Expect(_vorbelegung.Verfuegbar).ToHaveCountAsync(4);
        var teams = await _vorbelegung.Verfuegbar.AllInnerTextsAsync();

        // Ziehen, Doppelklick, Wählen und freien Platz anklicken
        await _vorbelegung.Verfuegbar.First.DragToAsync(_vorbelegung.Plaetze.Nth(0));
        await Expect(_vorbelegung.Plaetze.Nth(0)).ToHaveTextAsync(teams[0]);
        await _vorbelegung.Verfuegbar.First.DblClickAsync();
        await Expect(_vorbelegung.Plaetze.Nth(1)).ToHaveTextAsync(teams[1]);
        foreach (var platz in new[] { 2, 3 })
        {
            await _vorbelegung.Verfuegbar.First.ClickAsync();
            await _vorbelegung.Plaetze.Nth(platz).ClickAsync();
            await Expect(_vorbelegung.Plaetze.Nth(platz)).ToHaveTextAsync(teams[platz]);
        }
        await Expect(_vorbelegung.Verfuegbar).ToHaveCountAsync(0);

        await _vorbelegung.Entfernen.Nth(1).ClickAsync();
        await Expect(_vorbelegung.Verfuegbar).ToHaveTextAsync([teams[1]]);
        await _vorbelegung.Verfuegbar.First.DblClickAsync();
        await Expect(_vorbelegung.Verfuegbar).ToHaveCountAsync(0);

        await _vorbelegung.Abschliessen.ClickAsync();
        await Expect(_vorbelegung.Runde(HALBFINALE)).ToContainTextAsync("Abgeschlossen");
        await Expect(_vorbelegung.Entfernen).ToHaveCountAsync(0);
        (await SpieleAsync(name)).Should().Be(2);

        // Erneut geöffnet steht die Belegung da
        await _turniere.ErneutOeffnenAsync();
        await _turniere.AuswaehlenAsync(name);
        await _vorbelegung.OeffnenAsync();
        await _vorbelegung.RundeWaehlenAsync(HALBFINALE);
        await Expect(_vorbelegung.Plaetze).ToHaveTextAsync(teams.ToArray());

        await _vorbelegung.Zuruecksetzen.ClickAsync();
        await Expect(_vorbelegung.Verfuegbar).ToHaveCountAsync(4);
        (await SpieleAsync(name)).Should().Be(0);
    }

    [Fact]
    public async Task BegonneneVorbelegung_FragtBeimWechsel_UndWarntVorNeuladen()
    {
        await TurnierAnlegenAsync();
        await _vorbelegung.OeffnenAsync();
        await _vorbelegung.RundeWaehlenAsync(HALBFINALE);
        await _vorbelegung.Verfuegbar.First.DblClickAsync();
        await Expect(_vorbelegung.Entfernen).ToHaveCountAsync(1);

        // Rundenwechsel: „Nein“ lässt Auswahl und Platz stehen
        await _vorbelegung.Runde(FINALE).ClickAsync();
        await Expect(Seite.GetByTestId("Dialog")).ToContainTextAsync("Die Vorbelegung geht dabei verloren.");
        await Seite.GetByTestId("Dialog.Schliessen").ClickAsync();
        await Expect(_vorbelegung.Runde(HALBFINALE)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(_vorbelegung.Entfernen).ToHaveCountAsync(1);

        await Seite.WaitForFunctionAsync(
            "() => { const e = new Event('beforeunload', { cancelable: true }); window.dispatchEvent(e); return e.defaultPrevented; }");
        await Expect(Seite.Locator("[data-testid='Hauptfenster.Befehlsleiste'][data-status='Ungespeichert']")).ToHaveCountAsync(0);

        // Menüwechsel: genau eine Rückfrage
        await Seite.GetByTestId("Navigation.Mannschaften").ClickAsync();
        await Expect(Seite.GetByTestId("Dialog")).ToHaveCountAsync(1);
        await Seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(Seite.GetByTestId("Mannschaften.Formular")).ToBeVisibleAsync();
        await Expect(Seite.GetByTestId("Dialog")).ToHaveCountAsync(0);
    }

    /// <summary>Acht Teams, Gruppenphase, Halbfinale und Finale mit fester Paarung; die Übergänge aus den Vorschlägen,
    /// gespeichert. Danach ist das Turnier gewählt.</summary>
    private async Task<string> TurnierAnlegenAsync()
    {
        var name = RundenReiter.EindeutigerName();
        await _runden.TurnierAnlegenAsync(name, 8);
        await _runden.AnlegenAsync(GRUPPENPHASE, "Gruppenphase", 8, 4, gruppen: 2);
        await _runden.AnlegenAsync(HALBFINALE, "K.o.-Runde", 4, 2);
        await _runden.AnlegenAsync(FINALE, "Finale", 2, 1);
        await _runden.VorschlaegeUebernehmen.ClickAsync();
        await Expect(_runden.VorschlaegeUebernehmen).ToBeDisabledAsync();
        foreach (var runde in new[] { HALBFINALE, FINALE })
        {
            await _runden.AuswaehlenAsync(runde);
            await _runden.KlappbereichOeffnenAsync("AuslosungBereich");
            await _runden.Feld("PaarungFestVorgegeben").CheckAsync();
        }
        await _runden.SpeichernAsync();
        return name;
    }

    private Task<long> SpieleAsync(string turnier) => server.Datenbank.WertLesenAsync<long>(
        """
        SELECT COUNT(*) FROM "Spiele" s
        JOIN "TurnierRunden" r ON r."Id" = s."TurnierRundeId"
        JOIN "TurnierInstanzen" i ON i."Id" = r."TurnierInstanzId"
        WHERE i."Name" = @turnier AND r."Name" = @runde
        """, ("turnier", turnier), ("runde", HALBFINALE));
}
