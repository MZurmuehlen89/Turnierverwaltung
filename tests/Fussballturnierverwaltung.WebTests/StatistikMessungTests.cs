using System.Globalization;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Messungen zur Statistik (K10 aus #806), Median aus fünf Läufen in einer gespielten Liga mit 380 Spielen:
/// Reiter „Statistik“ öffnen und Tabellenverlauf öffnen (je ≤ 1 s), Hervorheben und Spieltag wählen (je ≤ 300 ms). Den
/// Reiterwechsel zum Spielplan misst <see cref="SimulationMessungTests"/> im Vergleich zweier Stände. Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*StatistikMessungTests"</code>
/// Das Ergebnis steht in <c>TestResults/webtest/messung-statistik.txt</c>.</summary>
public sealed class StatistikMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;
    private const int TEAMS = 20;
    private const string BEREIT = "document.querySelector(\"[data-testid='Hauptfenster.Ladezustand']\").dataset.status === 'Bereit'";

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(StatistikMessungTests))]
    public async Task Messung_Statistik()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "stat");
        var seite = sitzung.Seite;
        await seite.SetViewportSizeAsync(1920, 1080);
        var spielplan = new SpielplanSeite(seite);
        var statistik = new StatistikSeite(seite);
        await MessLiga.AuslosenAsync(seite);
        await MessLiga.SpielenAsync(seite, spielplan);

        var reiter = await ReiterOeffnenAsync(seite, spielplan, statistik);
        var verlauf = await VerlaufOeffnenAsync(seite, statistik);
        var hervorheben = await HervorhebenAsync(seite, statistik);
        var spieltag = await SpieltagWaehlenAsync(seite, statistik);

        var text = new StringBuilder().AppendLine(CultureInfo.InvariantCulture, $"Statistik (#806). Läufe je Messung: {LAEUFE}.");
        text.AppendLine(Messhilfe.Zeile("Reiter „Statistik“ öffnen", reiter, 1000));
        text.AppendLine(Messhilfe.Zeile("Tabellenverlauf öffnen", verlauf, 1000));
        text.AppendLine(Messhilfe.Zeile("Mannschaft hervorheben", hervorheben, 300));
        text.AppendLine(Messhilfe.Zeile("Spieltag wählen", spieltag, 300));
        File.WriteAllText(Path.Combine(WebTestUmgebung.ArtefaktOrdner, "messung-statistik.txt"), text.ToString());
        Console.WriteLine(text.ToString());
    }

    private static async Task<List<double>> ReiterOeffnenAsync(IPage seite, SpielplanSeite spielplan, StatistikSeite statistik)
    {
        List<double> werte = [];
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await spielplan.OeffnenAsync();
            werte.Add(await Messhilfe.MessenAsync(seite, "click",
                $"{Messhilfe.Anzahl("Statistik.Zeile")} === {TEAMS} && {BEREIT}", () => statistik.Reiter.ClickAsync()));
        }
        return werte;
    }

    private static async Task<List<double>> VerlaufOeffnenAsync(IPage seite, StatistikSeite statistik)
    {
        var eintrag = statistik.Auswertungen.Filter(new LocatorFilterOptions { HasText = "Tabellenverlauf" });
        List<double> werte = [];
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await statistik.AuswertungWaehlenAsync("Gesamt");
            // Fertig mit Kurve aller Mannschaften und der Tabelle darunter
            werte.Add(await Messhilfe.MessenAsync(seite, "click",
                $"document.querySelectorAll('polyline.verlauf-treffer').length === {TEAMS} && {Messhilfe.Anzahl("Tabelle.Zeile")} === {TEAMS} && {BEREIT}",
                () => eintrag.ClickAsync()));
        }
        return werte;
    }

    // Beim Öffnen ist der Erste hervorgehoben; ab der vierten Wahl weicht die älteste
    private static async Task<List<double>> HervorhebenAsync(IPage seite, StatistikSeite statistik)
    {
        List<double> werte = [];
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            var name = (await statistik.Hervorheben.Locator("option").Nth(1).InnerTextAsync()).Trim();
            werte.Add(await Messhilfe.MessenAsync(seite, "change",
                "[...document.querySelectorAll(\"[data-testid='Tabellenverlauf.Hervorhebung']\")]"
                + $".some(chip => chip.textContent.includes({System.Text.Json.JsonSerializer.Serialize(name)}))",
                () => statistik.Hervorheben.SelectOptionAsync(new SelectOptionValue { Index = 1 })));
            await Expect(statistik.Hervorhebungen.Last).ToContainTextAsync(name);
        }
        return werte;
    }

    private static async Task<List<double>> SpieltagWaehlenAsync(IPage seite, StatistikSeite statistik)
    {
        List<double> werte = [];
        foreach (var spieltag in new[] { 5, 12, 19, 26, 33 })
        {
            // Die Spalte muss vor der Messung im Fenster stehen, sonst zählte das Rollen mit
            await statistik.Spalte(spieltag).ScrollIntoViewIfNeededAsync();
            werte.Add(await Messhilfe.MessenAsync(seite, "click",
                $"document.querySelector(\"rect.verlauf-spalte[data-spieltag='{spieltag}'][data-status='gewaehlt']\") !== null"
                + $" && document.querySelector(\"[data-testid='Tabelle.Zeile'] td:nth-child(3)\")?.textContent.trim() === '{spieltag}' && {BEREIT}",
                () => statistik.SpaltenklickAsync(spieltag)));
        }
        return werte;
    }

    public static bool NichtAktiv => !MessungAktiv.Aktiv;
}
