using System.Globalization;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Messung der Auslosung (K10 aus #801) an einer Ligaphase (36 Teams): Teilnehmerpool mit allen übrigen Vereinen an der
/// Champions League, Töpfe und Gegnermatrix an der Conference League. Seite bedienbar und Auslosung öffnen (≤ 2 s),
/// Team markieren, verschieben und Team-Fokus (≤ 200 ms). Median aus fünf Läufen. Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*AuslosungMessungTests"</code>
/// Das Ergebnis steht in <c>TestResults/webtest/messung-auslosung.txt</c>.</summary>
public sealed class AuslosungMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;
    private const string LISTE = "[data-testid='Auslosung.Liste'] [role='option']";
    private const string POOL = "[data-testid='Teilnehmerpool.Pool'] [role='row']";
    private const string MARKIERT = "[data-testid='Teilnehmerpool.Weitere'] [role='row'][aria-selected='true']";
    private const string TOPF1 = "[data-testid='Auslosung.Topf1'] [role='row']";
    private const string MATRIX = "[data-testid='Ziehung.Matrix']";
    private const string FOKUS = "[data-testid='Auslosung.FokusGegner']";

    private const string ZUSTAND_ERREICHT = """
        ziel => new Promise(fertig => {
            const pruefen = () => {
                if (window.__t0 && document.querySelectorAll(ziel.selektor).length === ziel.anzahl)
                    requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)));
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    private IPage _seite = null!;
    private AuslosungSeite _auslosung = null!;
    private readonly List<string> _zeilen = [];

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(AuslosungMessungTests))]
    public async Task Messung_Ligaphase()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "am");
        _seite = sitzung.Seite;
        _auslosung = new AuslosungSeite(_seite);

        await TeilnehmerpoolMessenAsync();
        await ToepfeUndMatrixMessenAsync();

        Bericht(_zeilen);
    }

    // Champions League: Ligaphase mit Quoten, alle übrigen Vereine stehen in „Weitere verfügbar“
    private async Task TeilnehmerpoolMessenAsync()
    {
        await AuslosungAnlegenAsync("UEFA Champions League");

        List<double> seite = [], oeffnen = [], markieren = [], verschieben = [];
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await NeuOeffnenAsync(seite);
            // Alle Teams liegen in den Töpfen: geöffnet wird der Reiter „Lostöpfe“
            oeffnen.Add(await MessenAsync("click", TOPF1, 9, () => _seite.Locator(LISTE).First.ClickAsync()));
        }
        var reiter = await MessenAsync("click", POOL, 36, () => _auslosung.ReiterAsync("ReiterTeilnehmerpool"));
        _zeilen.Add($"Champions League: {await ZeilenzahlAsync("Teilnehmerpool.Weitere")} Zeilen in „Weitere verfügbar“.");
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            markieren.Add(await MessenAsync("click", MARKIERT, 1, () => _auslosung.Weitere.Nth(lauf).ClickAsync()));
            verschieben.Add(await MessenAsync("dblclick", POOL, 37, () => _auslosung.Weitere.Nth(lauf).DblClickAsync()));
            await _auslosung.Befehl("PoolNeuVorbelegen").ClickAsync();
            await Expect(_auslosung.Pool).ToHaveCountAsync(36);
        }

        _zeilen.AddRange([
            Zeile("Menü bis Seite bedienbar", seite, 2000),
            Zeile("Auslosung öffnen (Lostöpfe)", oeffnen, 2000),
            Zeile("Reiter Teilnehmerpool (ein Wert)", [reiter], 2000),
            Zeile("Team markieren", markieren, 200),
            Zeile("Team in den Pool verschieben", verschieben, 200),
        ]);
    }

    // Conference League: ohne Quoten steht jeder Verein in „Verfügbar“; ihre Auslosung geht auf
    private async Task ToepfeUndMatrixMessenAsync()
    {
        await AuslosungAnlegenAsync(TurniereSeite.VORLAGE);

        List<double> verschieben = [], oeffnen = [], fokus = [];
        var filter = _seite.GetByTestId("Auslosung.Filter");
        List<double> hinein = [];
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            // Aus dem Topf in die volle Liste: gemessen
            var team = await AuslosungSeite.Name(_auslosung.Topf(1).First).InnerTextAsync();
            verschieben.Add(await MessenAsync("click", TOPF1, 5, () => _auslosung.Topf(1).First.GetByRole(AriaRole.Button).ClickAsync()));
            // Aus der vollen Liste in den Topf: gemessen, mit dem obersten Verein, der gleich wieder geht
            var fremd = await AuslosungSeite.Name(_auslosung.Verfuegbar.First).InnerTextAsync();
            hinein.Add(await MessenAsync("dblclick", TOPF1, 6, () => _auslosung.Verfuegbar.First.DblClickAsync()));
            await _auslosung.Topf(1).Filter(new LocatorFilterOptions { HasText = fremd }).GetByRole(AriaRole.Button).ClickAsync();
            await Expect(_auslosung.Topf(1)).ToHaveCountAsync(5);
            // Dasselbe Team zurück (ein anderes könnte die Auslosung unlösbar machen): gesucht, ungemessen
            await filter.FillAsync(team);
            await _auslosung.Verfuegbar.Filter(new LocatorFilterOptions { HasText = team }).First.DblClickAsync();
            await filter.FillAsync("");
            await Expect(_auslosung.Topf(1)).ToHaveCountAsync(6);
        }
        _zeilen.Add($"Conference League: {await ZeilenzahlAsync("Auslosung.Verfuegbar")} Zeilen in „Verfügbar“.");

        await _auslosung.DurchfuehrenAsync();
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await NeuOeffnenAsync([]);
            oeffnen.Add(await MessenAsync("click", MATRIX, 6, () => _seite.Locator(LISTE).First.ClickAsync()));
            fokus.Add(await MessenAsync("click", FOKUS, 1, () => _seite.GetByTestId("Ziehung.MatrixTeam").Nth(lauf).ClickAsync()));
        }

        _zeilen.AddRange([
            Zeile("Team aus dem Topf verschieben", verschieben, 200),
            Zeile("Team in den Topf verschieben", hinein, 200),
            Zeile("Auslosung öffnen (Gegnermatrix)", oeffnen, 2000),
            Zeile("Team-Fokus", fokus, 200),
        ]);
    }

    // Lange Listen bauen nur die sichtbaren Zeilen; die Anzahl steht am Gitter
    private async Task<string?> ZeilenzahlAsync(string kennung) => await _seite.GetByTestId(kennung).GetAttributeAsync("aria-rowcount");

    private async Task AuslosungAnlegenAsync(string vorlage)
    {
        var turniere = new TurniereSeite(_seite);
        await turniere.OeffnenAsync();
        await turniere.AusVorlageAnlegenAsync(TurniereSeite.EindeutigerName(), vorlage, TurniereSeite.VARIANTE);
        await _auslosung.OeffnenAsync();
        await _auslosung.AnlegenAsync("Ligaphase", "Messung");
    }

    public static bool NichtAktiv => !MessungAktiv.Aktiv;

    // Verlässt die Seite und misst den Weg zurück: Menüklick, bis die Auslosungsliste steht
    private async Task NeuOeffnenAsync(List<double> werte)
    {
        await _seite.GetByTestId("Navigation.Mannschaften").ClickAsync();
        await Expect(_seite.GetByTestId("Mannschaften.Formular")).ToBeVisibleAsync();
        await Expect(_seite.Locator(".platzhalter-zeile")).ToHaveCountAsync(0);
        werte.Add(await MessenAsync("click", LISTE, 1, () => _auslosung.Menueeintrag.ClickAsync()));
        await _auslosung.BereitAsync();
    }

    private async Task<double> MessenAsync(string ereignis, string selektor, int anzahl, Func<Task> ausloesen)
    {
        await _seite.EvaluateAsync(Messhilfe.ZEIT_NEHMEN, ereignis);
        var messung = _seite.EvaluateAsync<double>(ZUSTAND_ERREICHT, new { selektor, anzahl });
        await ausloesen();
        return await Messhilfe.Ablauf(messung, $"{anzahl}× {selektor}");
    }

    private static string Zeile(string name, IReadOnlyList<double> werte, double ziel) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{name}: Median {Messhilfe.Median(werte):0} ms (Ziel ≤ {ziel:0} ms, {(Messhilfe.Median(werte) <= ziel ? "erreicht" : "VERFEHLT")}); " +
            $"Einzelwerte {string.Join(", ", werte.Select(w => w.ToString("0")))}");

    private static void Bericht(IReadOnlyList<string> zeilen)
    {
        var text = new StringBuilder().AppendLine(CultureInfo.InvariantCulture, $"Auslosung einer Ligaphase (36 Teams). Läufe je Messung: {LAEUFE}.");
        foreach (var zeile in zeilen) text.AppendLine(zeile);
        File.WriteAllText(Path.Combine(WebTestUmgebung.ArtefaktOrdner, "messung-auslosung.txt"), text.ToString());
        Console.WriteLine(text.ToString());
    }
}
