using System.Globalization;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Messung der Seite Turniere (K6 aus #799): Menüklick bis die Liste bedienbar ist (Ziel ≤ 2 s), Auswahl eines
/// Turniers aus einer Vorlage mit Gastgebern bis der Kopf geladen ist (≤ 1 s) und Tippen bis „Speichern“ frei ist
/// (≤ 200 ms) – einmal mit zugeklappten Bereichen, einmal mit offenen Gastgeber-Zeilen (je eine Auswahlliste über alle
/// Mannschaften). Gemessen wie in <see cref="MannschaftenMessungTests"/>, Median aus fünf Läufen. Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*TurniereMessungTests"</code>
/// Das Ergebnis steht in <c>TestResults/webtest/messung-turniere.txt</c>.</summary>
public sealed class TurniereMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;

    private const string LISTE_BEDIENBAR = """
        () => new Promise(fertig => {
            const pruefen = () => {
                if (window.__t0 && document.querySelector('[data-testid="Turnierkopf.Formular"]')
                    && document.querySelector('[data-testid="Turniere.Liste"] [role="treeitem"]'))
                    requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)));
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    private const string KOPF_GELADEN = """
        name => new Promise(fertig => {
            const pruefen = () => {
                const feld = document.querySelector('[data-testid="Turnierkopf.Name"]');
                const zustand = document.querySelector('[data-testid="Hauptfenster.Ladezustand"]');
                if (window.__t0 && feld && feld.value === name && zustand?.dataset.status === 'Bereit')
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

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(TurniereMessungTests))]
    public async Task Messung_MenuklickAuswahlUndTippen()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "t");
        var seite = sitzung.Seite;
        var turniere = new TurniereSeite(seite);
        await turniere.OeffnenAsync();
        var (klein, gross) = await AnlegenAsync(turniere);

        var oeffnen = new List<double>();
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await seite.GetByTestId("Navigation.Mannschaften").ClickAsync();
            await seite.GetByTestId("Mannschaften.Formular").WaitForAsync();
            await seite.EvaluateAsync(Messhilfe.ZEIT_NEHMEN, "click");
            var messung = seite.EvaluateAsync<double>(LISTE_BEDIENBAR);
            await turniere.Menueeintrag.ClickAsync();
            oeffnen.Add(await Messhilfe.Ablauf(messung, "Menüklick"));
        }

        var auswahl = new List<double>();
        await seite.GetByTestId("Turniere.Suche").FillAsync("");
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await turniere.Zeile(klein).ClickAsync();
            await Expect(turniere.Feld("Name")).ToHaveValueAsync(klein);
            await seite.EvaluateAsync(Messhilfe.ZEIT_NEHMEN, "click");
            var messung = seite.EvaluateAsync<double>(KOPF_GELADEN, gross);
            await turniere.Zeile(gross).ClickAsync();
            auswahl.Add(await Messhilfe.Ablauf(messung, "Auswahl"));
        }

        await turniere.AuswaehlenAsync(klein);
        var zu = await TippenAsync(seite, turniere);
        await seite.GetByTestId("Turniere.Suche").FillAsync("");
        await turniere.AuswaehlenAsync(gross);
        await Expect(turniere.Feld("GastgeberAuswahl")).ToHaveCountAsync(2);
        var offen = await TippenAsync(seite, turniere);

        Bericht(gross, oeffnen, auswahl, zu, offen);
    }

    /// <summary>Ein leeres Turnier und eines aus der Vorlage mit zwei gespeicherten Gastgebern.</summary>
    private static async Task<(string Klein, string Gross)> AnlegenAsync(TurniereSeite turniere)
    {
        var klein = TurniereSeite.EindeutigerName();
        await turniere.AnlegenAsync(klein);
        var gross = TurniereSeite.EindeutigerName();
        await turniere.AusVorlageAnlegenAsync(gross);
        await turniere.Feld("TitelGastgeberKopf").ClickAsync();
        string[] gastgeber = ["Spanien", "Frankreich"];
        for (var i = 0; i < gastgeber.Length; i++)
        {
            await turniere.Feld("GastgeberHinzufuegen").ClickAsync();
            var auswahl = turniere.Feld("GastgeberAuswahl").Nth(i);
            // Die Conference League lässt nur Vereine zu: der zweite und dritte Eintrag sind die ersten beiden Vereine
            await auswahl.SelectOptionAsync(new SelectOptionValue { Index = i + 1 });
        }
        await turniere.SpeichernAsync();
        return (klein, gross);
    }

    private static async Task<List<double>> TippenAsync(IPage seite, TurniereSeite turniere)
    {
        var werte = new List<double>();
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await Expect(turniere.Speichern).ToBeDisabledAsync();
            await turniere.Feld("Variante").FocusAsync();
            await seite.EvaluateAsync(Messhilfe.ZEIT_NEHMEN, "input");
            var messung = seite.EvaluateAsync<double>(SPEICHERN_FREI);
            await seite.Keyboard.TypeAsync("x");
            werte.Add(await Messhilfe.Ablauf(messung, "Tippen"));
            await turniere.Abbrechen.ClickAsync();
        }
        return werte;
    }

    public static bool NichtAktiv => !MessungAktiv.Aktiv;

    private static string Zeile(string name, IReadOnlyList<double> werte, double ziel) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{name}: Median {Messhilfe.Median(werte):0} ms (Ziel ≤ {ziel:0} ms, {(Messhilfe.Median(werte) <= ziel ? "erreicht" : "VERFEHLT")}); " +
            $"Einzelwerte {string.Join(", ", werte.Select(w => w.ToString("0")))}");

#pragma warning disable S107 // vier Messreihen und der Turniername gehören in denselben Bericht
    private static void Bericht(string name, List<double> oeffnen, List<double> auswahl, List<double> zu, List<double> offen)
    {
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Turnier „{name}“ aus {TurniereSeite.VORLAGE}. Läufe je Messung: {LAEUFE}.");
        text.AppendLine(Zeile("Menüklick bis Liste bedienbar", oeffnen, 2000));
        text.AppendLine(Zeile("Auswahl eines Turniers bis Kopf geladen", auswahl, 1000));
        text.AppendLine(Zeile("Tippen bis „Speichern“ frei, Bereiche zu", zu, 200));
        text.AppendLine(Zeile("Tippen bis „Speichern“ frei, zwei Gastgeber offen", offen, 200));
        var datei = Path.Combine(WebTestUmgebung.ArtefaktOrdner, "messung-turniere.txt");
        File.WriteAllText(datei, text.ToString());
        Console.WriteLine(text.ToString());
    }
#pragma warning restore S107
}
