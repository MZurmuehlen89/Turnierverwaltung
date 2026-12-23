using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Messungen zur Simulation (K12 aus #805), Median aus fünf Läufen: „Spielverlauf ansehen“ in einer gespielten
/// Liga mit 380 Spielen (≤ 1 s), „Einzelspiel simulieren“ (≤ 300 ms) und der Reiterwechsel zum Spielplan (höchstens 20 %
/// langsamer als vor #805). Dessen Mediane streuen zwischen zwei Läufen bis zum Doppelten, eine feste Grenze taugt nicht:
/// alten (1c355f4e) und neuen Stand im Wechsel messen, <b>beide gleich gebaut</b>: je ein eigener Worktree, je
/// <c>dotnet build src/Fussballturnierverwaltung.Web -c Release</c>, gewählt über <c>TURNIERVERWALTUNG_WEBTEST_APP</c>
/// (nur <c>--filter-method "*Messung_Reiterwechsel"</c>, die anderen Wege gibt es im alten Stand nicht). Gegen die
/// Web.dll im Quellbaum gemessen war derselbe neue Stand rund 80 ms langsamer. Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*SimulationMessungTests"</code>
/// Die Ergebnisse stehen in <c>TestResults/webtest/messung-simulation-*.txt</c>.</summary>
public sealed class SimulationMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;
    private const int JE_SPIELTAG = 10;

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(SimulationMessungTests))]
    public async Task Messung_Reiterwechsel()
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

        Bericht("reiterwechsel", Messhilfe.Zeile("Reiterwechsel zum Spielplan", wechseln));
    }

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(SimulationMessungTests))]
    public async Task Messung_SpielverlaufAnsehen()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "simv");
        var seite = sitzung.Seite;
        await seite.SetViewportSizeAsync(1920, 1080);
        var spielplan = new SpielplanSeite(seite);
        await MessLiga.AuslosenAsync(seite);
        await LigaSpielenAsync(seite, spielplan);

        List<double> ansehen = [];
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            // Je Lauf ein anderes Spiel, sonst stünde sein Bericht schon da
            await spielplan.OeffnenAsync();
            await spielplan.RundeWaehlenAsync(MessLiga.LIGA);
            var heim = await spielplan.Spalte("Heim").Nth(lauf).InnerTextAsync();
            await spielplan.Zeilen.Nth(lauf).ClickAsync();
            ansehen.Add(await BerichtMessenAsync(seite, "HeimName", heim,
                seite.GetByTestId("Befehlsleiste.SpielverlaufAnsehen")));
        }

        Bericht("ansehen", Messhilfe.Zeile("„Spielverlauf ansehen“ (Liga mit 380 Spielen)", ansehen, 1000));
    }

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(SimulationMessungTests))]
    public async Task Messung_Einzelspiel()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "sime");
        var einzel = new EinzelspielSeite(sitzung.Seite);
        await einzel.OeffnenAsync();

        List<double> simulieren = [];
        string[] gegner = ["Frankreich", "England", "Niederlande", "Dänemark", "Serbien"];
        foreach (var auswaerts in gegner)
        {
            await einzel.WaehlenAsync("Deutschland", auswaerts);
            simulieren.Add(await BerichtMessenAsync(sitzung.Seite, "AuswaertsName", auswaerts,
                einzel.Befehl("EinzelspielSimulieren")));
        }

        Bericht("einzelspiel", Messhilfe.Zeile("„Einzelspiel simulieren“", simulieren, 300));
    }

    // Klick bis zum Bericht der erwarteten Paarung samt Zeitleiste
    private static Task<double> BerichtMessenAsync(IPage seite, string feld, string mannschaft, ILocator knopf) =>
        Messhilfe.MessenAsync(seite, "click",
            $"document.querySelector(\"[data-testid='Spielbericht.Spiel'] [data-testid='SpielKopf.{feld}']\")?.textContent.trim() === {JsonSerializer.Serialize(mannschaft)}"
            + " && document.querySelector(\"[data-testid='Spielbericht.Spiel'] li\") !== null"
            + " && document.querySelector(\"[data-testid='Hauptfenster.Ladezustand']\").dataset.status === 'Bereit'",
            () => knopf.ClickAsync());

    private static async Task LigaSpielenAsync(IPage seite, SpielplanSeite spielplan)
    {
        await spielplan.OeffnenAsync();
        await spielplan.RundeWaehlenAsync(MessLiga.LIGA);
        await seite.GetByTestId("Befehlsleiste.Simulieren").ClickAsync();
        await seite.GetByTestId("Befehlsleiste.SimulierenRunde").ClickAsync();
        await Expect(spielplan.Ergebnisse.Last).ToContainTextAsync(new Regex(@"\d"), new LocatorAssertionsToContainTextOptions { Timeout = 60_000 });
        await spielplan.BereitAsync();
    }

    // Der Reiter Simulation behält Runde und Spiel und lädt beides bei jedem Reiterwechsel mit. Verglichen werden zwei
    // Sitzungen auf derselben gespielten Saison, eine mit geöffnetem Spielverlauf und eine ohne, abwechselnd gemessen:
    // So treffen Last und Aufwärmen beide Reihen gleich. Eine nur ausgeloste Liga (Messung_Reiterwechsel) taugt nicht
    // als Vergleich, mit Ergebnissen braucht schon der Reiter Spielplan ein Vielfaches.
    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(SimulationMessungTests))]
    public async Task Messung_ReiterwechselNachSpielverlauf()
    {
        await using var offen = await BrowserSitzung.OeffnenAsync(server, browser, "simn");
        await offen.Seite.SetViewportSizeAsync(1920, 1080);
        var spielplanOffen = new SpielplanSeite(offen.Seite);
        var turnier = await MessLiga.AuslosenAsync(offen.Seite);
        await LigaSpielenAsync(offen.Seite, spielplanOffen);
        await SpielverlaufOeffnenAsync(offen.Seite, spielplanOffen);

        await using var ohne = await BrowserSitzung.OeffnenAsync(server, browser, "simo");
        await ohne.Seite.SetViewportSizeAsync(1920, 1080);
        var spielplanOhne = await LigaOeffnenAsync(ohne.Seite, turnier);

        List<double> geschlossen = [];
        List<double> geoeffnet = [];
        // Der erste Durchgang lädt mehr nach als die folgenden und zählt nicht
        for (var lauf = 0; lauf <= LAEUFE; lauf++)
        {
            var ohneSpiel = await ReiterwechselAsync(ohne.Seite, spielplanOhne);
            var mitSpiel = await ReiterwechselAsync(offen.Seite, spielplanOffen);
            if (lauf == 0) continue;
            geschlossen.Add(ohneSpiel);
            geoeffnet.Add(mitSpiel);
        }

        Bericht("reiterwechsel-offen", Messhilfe.Zeile("Reiterwechsel zum Spielplan, Saison gespielt", geschlossen)
            + Environment.NewLine + Messhilfe.Zeile("Reiterwechsel zum Spielplan, Spielverlauf geöffnet", geoeffnet));
    }

    // „Spielverlauf ansehen“ für das erste Spiel, dann zurück auf den Spielplan
    private static async Task SpielverlaufOeffnenAsync(IPage seite, SpielplanSeite spielplan)
    {
        var heim = await spielplan.Spalte("Heim").First.InnerTextAsync();
        await spielplan.Zeilen.First.ClickAsync();
        await BerichtMessenAsync(seite, "HeimName", heim, seite.GetByTestId("Befehlsleiste.SpielverlaufAnsehen"));
        await spielplan.OeffnenAsync();
        await spielplan.RundeWaehlenAsync(MessLiga.LIGA);
    }

    private static async Task<SpielplanSeite> LigaOeffnenAsync(IPage seite, string turnier)
    {
        var auslosung = new AuslosungSeite(seite);
        await auslosung.OeffnenAsync();
        await auslosung.TurnierWaehlenAsync(turnier);
        var spielplan = new SpielplanSeite(seite);
        await spielplan.OeffnenAsync();
        await spielplan.RundeWaehlenAsync(MessLiga.LIGA);
        return spielplan;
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

    private static void Bericht(string name, string zeile)
    {
        var text = new StringBuilder().AppendLine(CultureInfo.InvariantCulture, $"Simulation (#805). Läufe je Messung: {LAEUFE}.");
        text.AppendLine(zeile);
        File.WriteAllText(Path.Combine(WebTestUmgebung.ArtefaktOrdner, $"messung-simulation-{name}.txt"), text.ToString());
        Console.WriteLine(text.ToString());
    }
}
