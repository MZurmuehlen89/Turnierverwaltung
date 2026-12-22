using System.Globalization;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Messung des Spielplans (K11 aus #803) mit einer Liga aus 380 Spielen, Median aus fünf Läufen: Runde öffnen
/// (≤ 1 s), „Alle Spieltage“ (≤ 200 ms), Spiel wählen und Tippen bis „Speichern“ aktiv (je ≤ 100 ms), die letzten
/// beiden in der Liste aller 380 Spiele. Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*SpielplanMessungTests"</code>
/// Das Ergebnis steht in <c>TestResults/webtest/messung-spielplan.txt</c>.</summary>
public sealed class SpielplanMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;
    private const int SPIELE = 380;
    private const int JE_SPIELTAG = 10;

    private IPage _seite = null!;
    private SpielplanSeite _spielplan = null!;

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(SpielplanMessungTests))]
    public async Task Messung_Spielplan()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "sm");
        _seite = sitzung.Seite;
        await _seite.SetViewportSizeAsync(1920, 1080);
        _spielplan = new SpielplanSeite(_seite);
        await MessLiga.AuslosenAsync(_seite);
        await _spielplan.OeffnenAsync();

        List<double> oeffnen = [], alle = [], waehlen = [], tippen = [];
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            oeffnen.Add(await RundeOeffnenAsync());
            alle.Add(await AlleSpieltageAsync());
            // Je Lauf ein anderes Spiel
            waehlen.Add(await SpielWaehlenAsync(3 + 3 * lauf));
            tippen.Add(await TippenAsync());
            await _seite.GetByTestId("Befehlsleiste.Abbrechen").ClickAsync();
            await Expect(_seite.GetByTestId("Ergebnis.Speichern")).ToBeDisabledAsync();
            await _spielplan.Spieltag.SelectOptionAsync(new SelectOptionValue { Label = "1. Spieltag" });
        }

        Bericht(
            Messhilfe.Zeile("Runde öffnen", oeffnen, 1000),
            Messhilfe.Zeile("„Alle Spieltage“ (380 Spiele)", alle, 200),
            Messhilfe.Zeile("Spiel wählen", waehlen, 100),
            Messhilfe.Zeile("Tippen bis „Speichern“ aktiv", tippen, 100));
    }

    private async Task<double> RundeOeffnenAsync()
    {
        await _spielplan.RundeWaehlenAsync(MessLiga.ENDRUNDE);
        await Expect(_spielplan.Zeilen).ToHaveCountAsync(0);
        return await Messhilfe.MessenAsync(_seite, "click",
            $"{Messhilfe.Anzahl("Spiel.Ergebnis")} === {JE_SPIELTAG} && document.querySelector(\"[data-testid='Hauptfenster.Ladezustand']\").dataset.status === 'Bereit'",
            () => _spielplan.Runde(MessLiga.LIGA).ClickAsync());
    }

    private async Task<double> AlleSpieltageAsync()
    {
        await _spielplan.BereitAsync();
        // Die lange Liste baut nur die sichtbaren Zeilen; ihre Länge steht in aria-rowcount
        return await Messhilfe.MessenAsync(_seite, "change",
            $"document.querySelector(\"[data-testid='Spielplan.Spiele']\").getAttribute('aria-rowcount') === '{SPIELE}' && {Messhilfe.Anzahl("Spiel.Ergebnis")} > {JE_SPIELTAG}",
            () => _spielplan.Spieltag.SelectOptionAsync(new SelectOptionValue { Label = "Alle Spieltage" }));
    }

    private async Task<double> SpielWaehlenAsync(int zeile)
    {
        // Ohne vorherige Wahl, sonst stünde die Leiste schon und die Messung endete sofort
        await Expect(_seite.GetByTestId("Ergebnis.Hinweis")).ToBeVisibleAsync();
        return await Messhilfe.MessenAsync(_seite, "click",
            $"{Messhilfe.Anzahl("Ergebnis.HeimTore")} === 1 && {Messhilfe.Anzahl("Ergebnis.Paarung")} === 1",
            () => _spielplan.Zeilen.Nth(zeile).ClickAsync());
    }

    // Leere Felder zählen als 0: Schon die erste Ziffer macht „Speichern“ aktiv
    private async Task<double> TippenAsync()
    {
        await Expect(_seite.GetByTestId("Ergebnis.Speichern")).ToBeDisabledAsync();
        await _spielplan.Feld("HeimTore").FocusAsync();
        return await Messhilfe.MessenAsync(_seite, "keydown",
            "document.querySelector(\"[data-testid='Ergebnis.Speichern']\").getAttribute('aria-disabled') !== 'true'",
            () => _seite.Keyboard.PressAsync("2"));
    }

    public static bool NichtAktiv => !MessungAktiv.Aktiv;

    private static void Bericht(params string[] zeilen)
    {
        var text = new StringBuilder().AppendLine(CultureInfo.InvariantCulture, $"Spielplan (#803). Läufe je Messung: {LAEUFE}.");
        foreach (var zeile in zeilen) text.AppendLine(zeile);
        File.WriteAllText(Path.Combine(WebTestUmgebung.ArtefaktOrdner, "messung-spielplan.txt"), text.ToString());
        Console.WriteLine(text.ToString());
    }
}
