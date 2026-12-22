using System.Globalization;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Messung des Turnierbaums (K10 aus #804) mit dem 64er-Pokal (63 Karten), Median aus fünf Läufen:
/// Gesamtübersicht öffnen (≤ 200 ms), blättern (≤ 100 ms), Klick auf eine Karte bis zur Spielliste (≤ 300 ms). Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*TurnierbaumMessungTests"</code>
/// Das Ergebnis steht in <c>TestResults/webtest/messung-turnierbaum.txt</c>.</summary>
public sealed class TurnierbaumMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;
    private const int KARTEN = 63;
    private const string ERSTE = "1. Runde";
    private const string ZWEITE = "2. Runde";
    private const string ACHTEL = "Achtelfinale";

    // Bis die Bedingung gilt und der Browser den Stand gezeichnet hat
    private const string BIS_ERFUELLT = """
        bedingung => new Promise(fertig => {
            const erfuellt = new Function('return ' + bedingung);
            const pruefen = () => {
                if (window.__t0 && erfuellt())
                    requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)));
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    private IPage _seite = null!;

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(TurnierbaumMessungTests))]
    public async Task Messung_Turnierbaum()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "bm");
        _seite = sitzung.Seite;
        await _seite.SetViewportSizeAsync(1920, 1080);
        var turniere = new TurnierbaumTurniere(_seite);
        var spielplan = new SpielplanSeite(_seite);
        var baum = new TurnierbaumSeite(_seite);
        await turniere.AnlegenAsync("DFB-Pokal", "64 Teams");
        await turniere.AuslosenAsync(ERSTE);
        await spielplan.OeffnenAsync();
        await spielplan.RundeWaehlenAsync(ERSTE);

        List<double> oeffnen = [], blaettern = [], klicken = [];
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await Expect(baum.Element("Gesamtuebersicht")).ToBeVisibleAsync();
            oeffnen.Add(await MessenAsync("click",
                $"{Anzahl("TurnierBaum.Karte")} === {KARTEN} && {Text("TurnierBaum.Zoom")}.includes('%')",
                () => baum.Element("Gesamtuebersicht").ClickAsync()));
            await baum.Element("Rundenweise").ClickAsync();

            blaettern.Add(await MessenAsync("click",
                $"{Text("TurnierBaum.LinkeSpalteName")} === '{ZWEITE}'",
                () => baum.Element("NaechsteRunde").ClickAsync()));
            await baum.Element("VorherigeRunde").ClickAsync();
            await Expect(baum.Element("LinkeSpalteName")).ToHaveTextAsync(ERSTE);

            // Von einer anderen Runde aus: Die Karte der 1. Runde holt deren Spiele zurück
            await spielplan.RundeWaehlenAsync(ACHTEL);
            klicken.Add(await MessenAsync("click",
                $"{Text("Spielplan.Kopfzeile")}.includes('{ERSTE}') && {Anzahl("Spiel.Ergebnis")} > 8",
                () => baum.LinkeKarten.Nth(lauf).ClickAsync()));
            await spielplan.BereitAsync();
        }

        Bericht(
            Messhilfe.Zeile("Gesamtübersicht öffnen (63 Karten)", oeffnen, 200),
            Messhilfe.Zeile("Blättern", blaettern, 100),
            Messhilfe.Zeile("Klick auf Karte bis Spielliste", klicken, 300));
    }

    private static string Anzahl(string kennung) => $"document.querySelectorAll(\"[data-testid='{kennung}']\").length";

    private static string Text(string kennung) =>
        $"(document.querySelector(\"[data-testid='{kennung}']\")?.textContent.trim() ?? '')";

    private async Task<double> MessenAsync(string ereignis, string bedingung, Func<Task> ausloesen)
    {
        await _seite.EvaluateAsync(Messhilfe.ZEIT_NEHMEN, ereignis);
        var messung = _seite.EvaluateAsync<double>(BIS_ERFUELLT, bedingung);
        await ausloesen();
        return await Messhilfe.Ablauf(messung, bedingung);
    }

    public static bool NichtAktiv => !MessungAktiv.Aktiv;

    private static void Bericht(params string[] zeilen)
    {
        var text = new StringBuilder().AppendLine(CultureInfo.InvariantCulture, $"Turnierbaum (#804). Läufe je Messung: {LAEUFE}.");
        foreach (var zeile in zeilen) text.AppendLine(zeile);
        File.WriteAllText(Path.Combine(WebTestUmgebung.ArtefaktOrdner, "messung-turnierbaum.txt"), text.ToString());
        Console.WriteLine(text.ToString());
    }
}
