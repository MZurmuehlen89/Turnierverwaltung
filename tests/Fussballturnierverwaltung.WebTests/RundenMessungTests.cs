using System.Globalization;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Messung des Reiters „Runden“ (K12 aus #816): Runde wählen bis das Formular geladen ist (≤ 1 s) und Tippen
/// bis „Speichern“ frei ist (≤ 200 ms), beides auch mit offener Übergangsregel aus zwölf Gruppen. Median aus fünf
/// Läufen. Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*RundenMessungTests"</code>
/// Das Ergebnis steht in <c>TestResults/webtest/messung-runden.txt</c>.</summary>
public sealed class RundenMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;
    private const int GRUPPEN = 12;
    private const string GRUPPENPHASE = "Gruppenphase";
    private const string ENDRUNDE = "Endrunde";

    private const string FORMULAR_GELADEN = """
        name => new Promise(fertig => {
            const pruefen = () => {
                const feld = document.querySelector('[data-testid="Runden.Name"]');
                if (window.__t0 && feld && feld.value === name)
                    requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)));
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    private const string REGEL_GELADEN = """
        zeilen => new Promise(fertig => {
            const pruefen = () => {
                if (window.__t0 && document.querySelectorAll('[data-testid="Runden.RegelPlatzVon"]').length === zeilen)
                    requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)));
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    private const string SPEICHERN_FREI = """
        () => new Promise(fertig => {
            const pruefen = () => {
                const knopf = document.querySelector('[data-testid="Befehlsleiste.Speichern"]');
                if (window.__t0 && knopf && !knopf.disabled)
                    requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)));
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(RundenMessungTests))]
    public async Task Messung_RundeWaehlenUndTippen()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "r");
        var seite = sitzung.Seite;
        await new TurniereSeite(seite).OeffnenAsync();
        var runden = new RundenReiter(seite);
        await AnlegenAsync(runden);

        var auswahl = await AuswahlAsync(seite, runden, mitRegel: false);
        var auswahlAusRegel = await AuswahlAsync(seite, runden, mitRegel: true);
        var regel = await RegelAsync(seite, runden);
        var zu = await TippenAsync(seite, runden, mitRegel: false);
        var offen = await TippenAsync(seite, runden, mitRegel: true);

        Bericht(
            Zeile("Runde wählen bis Formular geladen", auswahl, 1000),
            Zeile($"Runde wählen, während die Regel mit {GRUPPEN} Gruppen offen ist", auswahlAusRegel, 1000),
            Zeile($"Regel mit {GRUPPEN} Gruppen öffnen", regel, 1000),
            Zeile("Tippen bis „Speichern“ frei, Regel zu", zu, 200),
            Zeile($"Tippen bis „Speichern“ frei, Regel mit {GRUPPEN} Gruppen offen", offen, 200));
    }

    /// <summary>48 Teams in zwölf Gruppen, eine Folgerunde und die Regel dazwischen, gespeichert.</summary>
    private static async Task AnlegenAsync(RundenReiter runden)
    {
        await runden.TurnierAnlegenAsync(RundenReiter.EindeutigerName(), 48);
        await runden.AnlegenAsync(GRUPPENPHASE, "Gruppenphase", 48, 24, gruppen: GRUPPEN);
        await runden.AnlegenAsync(ENDRUNDE, "Liga", 24, 1);
        await runden.AuswaehlenAsync(GRUPPENPHASE);
        await runden.AusgehendeRegelAnlegenAsync(ENDRUNDE);
        await runden.SpeichernAsync();
    }

    private static async Task RegelOeffnenAsync(RundenReiter runden)
    {
        await runden.AuswaehlenAsync(GRUPPENPHASE);
        await runden.KlappbereichOeffnenAsync("UebergaengeBereich");
        await runden.Feld("RegelAuswaehlen").ClickAsync();
        await Expect(runden.Feld("RegelPlatzVon")).ToHaveCountAsync(GRUPPEN);
    }

    private static async Task<List<double>> AuswahlAsync(IPage seite, RundenReiter runden, bool mitRegel)
    {
        var werte = new List<double>();
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            var (von, nach) = mitRegel ? (GRUPPENPHASE, ENDRUNDE) : (ENDRUNDE, GRUPPENPHASE);
            if (mitRegel) await RegelOeffnenAsync(runden);
            else await runden.AuswaehlenAsync(von);
            await seite.EvaluateAsync(Messhilfe.ZEIT_NEHMEN, "click");
            var messung = seite.EvaluateAsync<double>(FORMULAR_GELADEN, nach);
            await runden.Eintrag(nach).ClickAsync();
            werte.Add(await Messhilfe.Ablauf(messung, "Runde wählen"));
        }
        return werte;
    }

    private static async Task<List<double>> RegelAsync(IPage seite, RundenReiter runden)
    {
        var werte = new List<double>();
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await runden.AuswaehlenAsync(ENDRUNDE);
            await runden.AuswaehlenAsync(GRUPPENPHASE);
            await runden.KlappbereichOeffnenAsync("UebergaengeBereich");
            await seite.EvaluateAsync(Messhilfe.ZEIT_NEHMEN, "click");
            var messung = seite.EvaluateAsync<double>(REGEL_GELADEN, GRUPPEN);
            await runden.Feld("RegelAuswaehlen").ClickAsync();
            werte.Add(await Messhilfe.Ablauf(messung, "Regel öffnen"));
        }
        return werte;
    }

    private static async Task<List<double>> TippenAsync(IPage seite, RundenReiter runden, bool mitRegel)
    {
        var werte = new List<double>();
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            if (mitRegel) await RegelOeffnenAsync(runden);
            else await runden.AuswaehlenAsync(GRUPPENPHASE);
            await Expect(runden.Speichern).ToBeDisabledAsync();
            await runden.Feld("Name").FocusAsync();
            await seite.Keyboard.PressAsync("End");
            await seite.EvaluateAsync(Messhilfe.ZEIT_NEHMEN, "input");
            var messung = seite.EvaluateAsync<double>(SPEICHERN_FREI);
            await seite.Keyboard.TypeAsync("x");
            werte.Add(await Messhilfe.Ablauf(messung, "Tippen"));
            await seite.GetByTestId("Befehlsleiste.Abbrechen").ClickAsync();
            await Expect(runden.Speichern).ToBeDisabledAsync();
        }
        return werte;
    }

    public static bool NichtAktiv => !MessungAktiv.Aktiv;

    private static string Zeile(string name, IReadOnlyList<double> werte, double ziel) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{name}: Median {Messhilfe.Median(werte):0} ms (Ziel ≤ {ziel:0} ms, {(Messhilfe.Median(werte) <= ziel ? "erreicht" : "VERFEHLT")}); " +
            $"Einzelwerte {string.Join(", ", werte.Select(w => w.ToString("0")))}");

    private static void Bericht(params string[] zeilen)
    {
        var text = new StringBuilder().AppendLine(CultureInfo.InvariantCulture, $"Reiter „Runden“. Läufe je Messung: {LAEUFE}.");
        foreach (var zeile in zeilen) text.AppendLine(zeile);
        File.WriteAllText(Path.Combine(WebTestUmgebung.ArtefaktOrdner, "messung-runden.txt"), text.ToString());
        Console.WriteLine(text.ToString());
    }
}
