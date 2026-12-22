using System.Globalization;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Messung zur Simulation im Turnier (K12 aus #805) mit einer Liga aus 380 Spielen, Median aus fünf Läufen:
/// Reiterwechsel zum Spielplan (höchstens 20 % langsamer als vor #805). Die Mediane streuen zwischen zwei Läufen bis zum
/// Doppelten, eine feste Grenze taugt deshalb nicht: alten und neuen Stand im Wechsel messen, den alten über
/// <c>TURNIERVERWALTUNG_WEBTEST_APP</c> mit einer Web.dll aus 1c355f4e. Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*SimulationMessungTests"</code>
/// Das Ergebnis steht in <c>TestResults/webtest/messung-simulation.txt</c>.</summary>
public sealed class SimulationMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;
    private const int JE_SPIELTAG = 10;

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(SimulationMessungTests))]
    public async Task Messung_Simulation()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "sim");
        var seite = sitzung.Seite;
        await seite.SetViewportSizeAsync(1920, 1080);
        var spielplan = new SpielplanSeite(seite);
        await MessLiga.AuslosenAsync(seite);
        await spielplan.OeffnenAsync();
        await spielplan.RundeWaehlenAsync(MessLiga.LIGA);

        List<double> wechseln = [];
        for (var lauf = 0; lauf < LAEUFE; lauf++)
            wechseln.Add(await ReiterwechselAsync(seite, spielplan));

        Bericht(Messhilfe.Zeile("Reiterwechsel zum Spielplan", wechseln));
    }

    private static async Task<double> ReiterwechselAsync(IPage seite, SpielplanSeite spielplan)
    {
        await seite.GetByTestId("Turnierdurchfuehrung.Reiter.Auslosung").ClickAsync();
        await Expect(seite.GetByRole(AriaRole.Listbox, new PageGetByRoleOptions { Name = "Auslosungen" })).ToBeVisibleAsync();
        await spielplan.BereitAsync();
        return await Messhilfe.MessenAsync(seite, "click",
            $"{Messhilfe.Anzahl("Spiel.Ergebnis")} === {JE_SPIELTAG} && document.querySelector(\"[data-testid='Hauptfenster.Ladezustand']\").dataset.status === 'Bereit'",
            () => spielplan.Reiter.ClickAsync());
    }

    public static bool NichtAktiv => !MessungAktiv.Aktiv;

    private static void Bericht(params string[] zeilen)
    {
        var text = new StringBuilder().AppendLine(CultureInfo.InvariantCulture, $"Simulation (#805). Läufe je Messung: {LAEUFE}.");
        foreach (var zeile in zeilen) text.AppendLine(zeile);
        File.WriteAllText(Path.Combine(WebTestUmgebung.ArtefaktOrdner, "messung-simulation.txt"), text.ToString());
        Console.WriteLine(text.ToString());
    }
}
