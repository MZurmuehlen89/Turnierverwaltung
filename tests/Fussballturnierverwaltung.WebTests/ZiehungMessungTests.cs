using System.Globalization;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Messung der Ziehung (K9 aus #802) bei 1920×1080: „Weiter“ der TV-Ziehung in der Ligaphase (Conference
/// League, 36 Teams) und ein Zug der Ziehung von Hand mit 48 Teams, je ≤ 200 ms, Median aus fünf Läufen. Dazu, ob im
/// Vollbild zwölf Gruppen ohne Rollen Platz finden (K11), bei der Ziehung von Hand und im Zwischenstand der TV-Ziehung.
/// Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*ZiehungMessungTests"</code>
/// Das Ergebnis steht in <c>TestResults/webtest/messung-ziehung.txt</c>.</summary>
public sealed class ZiehungMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;
    private const string RANGLISTE = "UEFA-Klub-Koeffizient (Kassies)";

    // Bis der Text des Elements ein anderer ist und der Browser ihn gezeichnet hat
    private const string TEXT_GEAENDERT = """
        ziel => new Promise(fertig => {
            const pruefen = () => {
                const element = document.querySelector(ziel.selektor);
                if (window.__t0 && element && element.textContent !== ziel.vorher)
                    requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)));
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    // Wie weit der Inhalt über das Fenster hinausragt (Seite oder ein rollender Bereich), in Pixeln
    private const string UEBERSTAND = """
        () => Math.max(...[document.documentElement, ...document.querySelectorAll('.rahmen, .hauptbereich, .seite')]
            .map(e => e.scrollHeight - e.clientHeight))
        """;

    private IPage _seite = null!;
    private AuslosungSeite _auslosung = null!;
    private TurniereSeite _turniere = null!;
    private readonly List<string> _zeilen = [];

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(ZiehungMessungTests))]
    public async Task Messung_Ziehung()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "zm");
        _seite = sitzung.Seite;
        await _seite.SetViewportSizeAsync(1920, 1080);
        _auslosung = new AuslosungSeite(_seite);
        _turniere = new TurniereSeite(_seite);

        await TvLigaphaseMessenAsync();
        await HandZiehungMessenAsync();
        await TvZwischenstandPruefenAsync();

        Bericht();
    }

    private async Task TvLigaphaseMessenAsync()
    {
        await _turniere.OeffnenAsync();
        await _turniere.AusVorlageAnlegenAsync(TurniereSeite.EindeutigerName(), TurniereSeite.VORLAGE, TurniereSeite.VARIANTE);
        await _auslosung.OeffnenAsync();
        await _auslosung.AnlegenAsync("Ligaphase", "Messung TV");
        await _auslosung.TvModusStartenAsync(manuell: true);

        List<double> weiter = [];
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await Expect(_auslosung.Weiter).ToBeEnabledAsync();
            weiter.Add(await TextAenderungMessenAsync("[data-testid='Ziehung.Banner']", () => _auslosung.Weiter.ClickAsync()));
        }
        _zeilen.Add(Messhilfe.Zeile("TV-Ziehung Ligaphase: „Weiter“ bis zum neuen Schritt", weiter, 200));
        await _auslosung.Befehl("ZiehungRestAnzeigen").ClickAsync();
        await Expect(_auslosung.TvAnzeige).ToHaveCountAsync(0);
    }

    private async Task HandZiehungMessenAsync()
    {
        await GruppenphaseMit48TeamsAsync("Manuell");
        await _auslosung.Befehl("AuslosungDurchfuehren").ClickAsync();
        await Expect(_auslosung.HandWaehlbarImFokus).ToHaveCountAsync(1);
        await _auslosung.Vollbild.ClickAsync();
        await Expect(_auslosung.Menue).ToBeHiddenAsync();
        _zeilen.Add(await PlatzAsync("Ziehung von Hand, Vollbild, 12 Gruppen und 4 Töpfe zu 12"));

        List<double> zug = [];
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            var ziel = _auslosung.HandWaehlbar("Team").Or(_auslosung.HandWaehlbar("Gruppe")).Or(_auslosung.HandWaehlbar("Platz")).First;
            zug.Add(await TextAenderungMessenAsync("[data-testid='HandZiehung.Ansage']", () => ziel.ClickAsync()));
        }
        _zeilen.Add(Messhilfe.Zeile("Ziehung von Hand mit 48 Teams: ein Zug bis zur neuen Ansage", zug, 200));
        await _auslosung.Befehl("HandZiehungAbbrechen").ClickAsync();
        await _seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(_auslosung.Zuweisung).ToBeVisibleAsync();
    }

    // Der erste Zwischenstand kommt, wenn Topf 1 gezogen ist
    private async Task TvZwischenstandPruefenAsync()
    {
        await GruppenphaseMit48TeamsAsync("Nach Töpfen");
        await _auslosung.TvModusStartenAsync(manuell: true);
        await _auslosung.Vollbild.ClickAsync();
        var zwischenstand = _seite.GetByTestId("Ziehung.Gruppe");
        for (var druck = 0; druck < 200 && await zwischenstand.CountAsync() == 0; druck++)
        {
            await Expect(_auslosung.Weiter).ToBeEnabledAsync();
            await _auslosung.Weiter.ClickAsync();
        }
        await Expect(zwischenstand).ToHaveCountAsync(12);
        _zeilen.Add(await PlatzAsync("TV-Ziehung, Vollbild, Zwischenstand mit 12 Gruppen und 4 Töpfen"));
        await _auslosung.Befehl("ZiehungRestAnzeigen").ClickAsync();
    }

    private async Task GruppenphaseMit48TeamsAsync(string art)
    {
        var turnier = await _turniere.TurnierMitEinerRundeAnlegenAsync(TurniereSeite.GRUPPENPHASE, 48, 24, gruppen: 12);
        await _auslosung.OeffnenAsync();
        await Expect(_auslosung.Turniername).ToHaveTextAsync(turnier);
        await _auslosung.AnlegenAsync(TurniereSeite.GRUPPENPHASE, "Messung", art);
        await _auslosung.RanglisteWaehlenAsync(RANGLISTE);
        await _auslosung.AutomatischBefuellenAsync();
        await Expect(_auslosung.Zuweisung).ToContainTextAsync("Alle 48 Teams zugewiesen");
    }

    private async Task<double> TextAenderungMessenAsync(string selektor, Func<Task> ausloesen)
    {
        var vorher = await _seite.Locator(selektor).TextContentAsync();
        await _seite.EvaluateAsync(Messhilfe.ZEIT_NEHMEN, "click");
        var messung = _seite.EvaluateAsync<double>(TEXT_GEAENDERT, new { selektor, vorher });
        await ausloesen();
        return await Messhilfe.Ablauf(messung, $"neuer Text in {selektor}");
    }

    private async Task<string> PlatzAsync(string was)
    {
        await _seite.ScreenshotAsync(new() { Path = Path.Combine(WebTestUmgebung.ArtefaktOrdner, $"vollbild-{_zeilen.Count}.png"), FullPage = true });
        var ueberstand = await _seite.EvaluateAsync<double>(UEBERSTAND);
        return string.Create(CultureInfo.InvariantCulture,
            $"{was}: {(ueberstand <= 0 ? "passt ohne Rollen" : $"ROLLT, {ueberstand:0} px zu hoch")} (1920×1080, ohne Browserleiste)");
    }

    public static bool NichtAktiv => !MessungAktiv.Aktiv;

    private void Bericht()
    {
        var text = new StringBuilder().AppendLine(CultureInfo.InvariantCulture, $"Ziehung (#802). Läufe je Messung: {LAEUFE}.");
        foreach (var zeile in _zeilen) text.AppendLine(zeile);
        File.WriteAllText(Path.Combine(WebTestUmgebung.ArtefaktOrdner, "messung-ziehung.txt"), text.ToString());
        Console.WriteLine(text.ToString());
    }
}
