using System.Globalization;
using System.Text;
using Microsoft.Playwright;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Messung der Ranglisten-Seite mit der größten Rangliste des Seeds (K6 aus #798): Menüklick bis die Liste bedienbar
/// ist (Ziel &lt; 1 s), Auswahl dieser Rangliste bis die Tabelle steht (&lt; 500 ms), ↑/↓ mit einer Markierung bis der Eintrag
/// seinen neuen Rang zeigt (&lt; 300 ms) und Tippen in die Suchbox „Hinzufügen“ bis die Vorschläge nachgezogen sind (&lt; 200 ms je
/// Zeichen). Gemessen wie in <see cref="MannschaftenMessungTests"/>: <c>performance.now()</c> im Browser vom Ereignis bis zwei
/// Bildwechsel nach dem Zustand, Median aus fünf Läufen. Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*RanglistenMessungTests"</code>
/// Das Ergebnis steht in <c>TestResults/webtest/messung-ranglisten.txt</c>.</summary>
public sealed class RanglistenMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;
    private const string SUCHBEGRIFF = "Bayern";

    private const string ZEIT_NEHMEN =
        "art => { window.__t0 = 0; document.addEventListener(art, () => { window.__t0 = performance.now(); }, { capture: true, once: true }); }";

    private const string FERTIG_NACH_ZWEI_BILDERN = "requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)))";

    private const string LISTE_BEDIENBAR = $$"""
        () => new Promise(fertig => {
            const pruefen = () => {
                if (window.__t0 && document.querySelector('[data-testid="Ranglisten.Formular"]')
                    && document.querySelector('[data-testid="Ranglisten.Liste"] [role="option"]'))
                    {{FERTIG_NACH_ZWEI_BILDERN}};
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    private const string TABELLE_STEHT = $$"""
        erwartet => new Promise(fertig => {
            const pruefen = () => {
                const tabelle = document.querySelector('[data-testid="Ranglisten.Eintraege"]');
                if (window.__t0 && tabelle && tabelle.querySelectorAll('[role="row"].markierliste-zeile').length === erwartet)
                    {{FERTIG_NACH_ZWEI_BILDERN}};
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    private const string RANG_ERREICHT = $$"""
        ([name, rang]) => new Promise(fertig => {
            const pruefen = () => {
                const zeilen = [...document.querySelectorAll('[data-testid="Ranglisten.Eintraege"] [role="row"].markierliste-zeile')];
                const z = zeilen.find(r => r.querySelector('[data-testid="Ranglisten.EintragName"]')?.textContent === name);
                if (window.__t0 && z && Number(z.querySelector('[data-testid="Ranglisten.EintragRang"]').textContent) === rang)
                    {{FERTIG_NACH_ZWEI_BILDERN}};
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    // Fertig, sobald sich der Text der Vorschlagsliste gegenüber dem Stand beim Tippen geändert hat
    private const string VORSCHLAEGE_NACHGEZOGEN = $$"""
        vorher => new Promise(fertig => {
            const pruefen = () => {
                const liste = document.querySelector('[data-testid="Ranglisten.Hinzufuegen.Vorschlaege"]');
                if (window.__t0 && (liste?.textContent ?? '') !== vorher)
                    {{FERTIG_NACH_ZWEI_BILDERN}};
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(RanglistenMessungTests))]
    public async Task Messung_MenuklickAuswahlVerschiebenUndSuchbox()
    {
        var (name, anzahl) = await GroessteRanglisteAsync();
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "r");
        var seite = sitzung.Seite;
        var ranglisten = new RanglistenSeite(seite);

        // Menüklick bis Liste bedienbar: je Lauf von der Startseite aus (Mannschaften dazwischen)
        var oeffnen = new List<double>();
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await seite.GetByTestId("Navigation.Mannschaften").ClickAsync();
            await seite.GetByTestId("Mannschaften.Formular").WaitForAsync();
            await seite.EvaluateAsync(ZEIT_NEHMEN, "click");
            var messung = seite.EvaluateAsync<double>(LISTE_BEDIENBAR);
            await ranglisten.Menueeintrag.ClickAsync();
            oeffnen.Add(await Ablauf(messung, "Menüklick"));
        }

        // Auswahl der größten Rangliste: zwischen den Läufen eine kleine wählen, damit die Tabelle neu entsteht
        var klein = (await server.Datenbank.SpalteLesenAsync(
            "SELECT r.\"Name\" FROM \"Ranglisten\" r LEFT JOIN \"RanglistenEintraege\" e ON e.\"RanglisteId\" = r.\"Id\" " +
            "GROUP BY r.\"Id\", r.\"Name\" ORDER BY COUNT(e.\"Id\"), r.\"Name\" LIMIT 1")).Single();
        await ranglisten.Feld("Suche").FillAsync("");
        var auswahl = new List<double>();
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await ranglisten.Zeile(klein).ClickAsync();
            await ranglisten.Tabelle.WaitForAsync();
            await seite.EvaluateAsync(ZEIT_NEHMEN, "click");
            var messung = seite.EvaluateAsync<double>(TABELLE_STEHT, anzahl);
            await ranglisten.Zeile(name).ClickAsync();
            auswahl.Add(await Ablauf(messung, "Auswahl"));
        }

        // ↑/↓ mit einer Markierung: der Eintrag in der Mitte rückt einen Rang nach unten, dann wieder nach oben
        var mitte = await ranglisten.Namen.Nth(anzahl / 2).TextContentAsync() ?? throw new InvalidOperationException();
        var rang = anzahl / 2 + 1;
        await ranglisten.MarkierenAsync(mitte);
        var runter = new List<double>();
        var hoch = new List<double>();
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await seite.EvaluateAsync(ZEIT_NEHMEN, "click");
            var messungRunter = seite.EvaluateAsync<double>(RANG_ERREICHT, new object[] { mitte, rang + 1 });
            await ranglisten.Feld("Runter").ClickAsync();
            runter.Add(await Ablauf(messungRunter, "Runter"));

            await seite.EvaluateAsync(ZEIT_NEHMEN, "click");
            var messungHoch = seite.EvaluateAsync<double>(RANG_ERREICHT, new object[] { mitte, rang });
            await ranglisten.Feld("Hoch").ClickAsync();
            hoch.Add(await Ablauf(messungHoch, "Hoch"));
        }

        // Tippen in die Suchbox „Hinzufügen“, Zeichen für Zeichen; Median über alle Zeichen und Läufe
        var tippen = new List<double>();
        var unveraendert = 0;
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            var feld = ranglisten.HinzufuegenFeld;
            await feld.FillAsync("");
            await feld.FocusAsync();
            for (var stelle = 1; stelle <= SUCHBEGRIFF.Length; stelle++)
            {
                var vorher = await seite.GetByTestId("Ranglisten.Hinzufuegen.Vorschlaege").TextContentAsync(new() { Timeout = 500 })
                    .ContinueWith(t => t.IsCompletedSuccessfully ? t.Result ?? "" : "");
                await seite.EvaluateAsync(ZEIT_NEHMEN, "input");
                var messung = seite.EvaluateAsync<double>(VORSCHLAEGE_NACHGEZOGEN, vorher);
                await seite.Keyboard.TypeAsync(SUCHBEGRIFF[stelle - 1].ToString());
                // Bleiben die Vorschläge für das neue Zeichen gleich, ändert sich der Text nie: das Zeichen zählt nicht
                try { tippen.Add(await messung.WaitAsync(TimeSpan.FromSeconds(3))); }
                catch (TimeoutException) { unveraendert++; }
            }
        }

        Bericht(name, anzahl, new Messwerte(oeffnen, auswahl, runter, hoch, tippen), unveraendert);
    }

    private async Task<(string Name, int Anzahl)> GroessteRanglisteAsync()
    {
        var name = (await server.Datenbank.SpalteLesenAsync(
            """
            SELECT r."Name" FROM "Ranglisten" r JOIN "RanglistenEintraege" e ON e."RanglisteId" = r."Id"
            GROUP BY r."Id", r."Name" ORDER BY COUNT(*) DESC LIMIT 1
            """)).Single();
        var anzahl = await server.Datenbank.WertLesenAsync<int>(
            "SELECT COUNT(*) FROM \"RanglistenEintraege\" e JOIN \"Ranglisten\" r ON r.\"Id\" = e.\"RanglisteId\" WHERE r.\"Name\" = @n", ("n", name));
        return (name, anzahl);
    }

    /// <summary>Begrenzt eine Messung: ein nie erfüllter Zustand soll scheitern statt hängen.</summary>
    private static async Task<double> Ablauf(Task<double> messung, string was)
    {
        try { return await messung.WaitAsync(TimeSpan.FromSeconds(20)); }
        catch (TimeoutException) { throw new TimeoutException($"Zustand nie erreicht: {was}"); }
    }

    public static bool NichtAktiv => !MessungAktiv.Aktiv;

    private static double Median(IReadOnlyList<double> werte) => werte.Order().ElementAt(werte.Count / 2);

    private static string Zeile(string name, IReadOnlyList<double> werte, double ziel) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{name}: Median {Median(werte):0} ms (Ziel < {ziel:0} ms, {(Median(werte) < ziel ? "erreicht" : "VERFEHLT")}); " +
            $"Einzelwerte {string.Join(", ", werte.Select(w => w.ToString("0")))}");

    private sealed record Messwerte(List<double> Oeffnen, List<double> Auswahl, List<double> Runter, List<double> Hoch,
        List<double> Tippen);

    private static void Bericht(string name, int anzahl, Messwerte werte, int unveraendert)
    {
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"Rangliste „{name}“ mit {anzahl} Einträgen. Läufe je Messung: {LAEUFE}.");
        text.AppendLine(Zeile("Menüklick bis Liste bedienbar", werte.Oeffnen, 1000));
        text.AppendLine(Zeile("Auswahl der Rangliste bis Tabelle steht", werte.Auswahl, 500));
        text.AppendLine(Zeile("↓ mit einer Markierung", werte.Runter, 300));
        text.AppendLine(Zeile("↑ mit einer Markierung", werte.Hoch, 300));
        text.AppendLine(Zeile($"Tippen in die Suchbox („{SUCHBEGRIFF}“, je Zeichen)", werte.Tippen, 200));
        if (unveraendert > 0) text.AppendLine($"({unveraendert} Zeichen ohne Änderung der Vorschläge, nicht gezählt)");
        var datei = Path.Combine(WebTestUmgebung.ArtefaktOrdner, "messung-ranglisten.txt");
        File.WriteAllText(datei, text.ToString());
        Console.WriteLine(text.ToString());
    }
}
