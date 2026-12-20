using System.Globalization;
using System.Text;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Messung des Reiters „Vorbelegung“ (K11 aus #800) an der größten Vorlage mit fester Paarung (FIFA WM mit
/// 48 Teams, Sechzehntelfinale, 32 Plätze): Runde wählen bis die Plätze stehen (≤ 1 s) und Platzieren bis sichtbar
/// (≤ 200 ms). Median aus fünf Läufen. Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*VorbelegungMessungTests"</code>
/// Das Ergebnis steht in <c>TestResults/webtest/messung-vorbelegung.txt</c>.</summary>
public sealed class VorbelegungMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;
    private const string RUNDE = "Sechzehntelfinale";
    private const string ANDERE = "Achtelfinale";
    private const int PLAETZE = 32;

    private const string PLAETZE_STEHEN = """
        anzahl => new Promise(fertig => {
            const pruefen = () => {
                if (window.__t0 && document.querySelectorAll('[data-testid="Vorbelegung.Platz"]').length === anzahl)
                    requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)));
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    private const string PLATZIERT = """
        anzahl => new Promise(fertig => {
            const pruefen = () => {
                if (window.__t0 && document.querySelectorAll('[data-testid="Vorbelegung.Entfernen"]').length === anzahl)
                    requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)));
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(VorbelegungMessungTests))]
    public async Task Messung_RundeWaehlenUndPlatzieren()
    {
        await using var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "vm");
        var seite = sitzung.Seite;
        var turniere = new TurniereSeite(seite);
        var vorbelegung = new VorbelegungReiter(seite);
        await turniere.OeffnenAsync();
        await seite.GetByTestId("Turniere.AnsichtVorlagen").ClickAsync();
        await seite.GetByTestId("Turniere.Suche").FillAsync("48 Teams · ab 2026");
        await turniere.Zeile("FIFA WM").ClickAsync();
        await vorbelegung.OeffnenAsync();
        // Die Vorlage liefert die Paarungen abgeschlossen aus: für die Messung der Züge wieder öffnen
        await vorbelegung.RundeWaehlenAsync(RUNDE);
        await vorbelegung.Zuruecksetzen.ClickAsync();
        await Expect(vorbelegung.Verfuegbar.First).ToBeVisibleAsync();

        var waehlen = new List<double>();
        var platzieren = new List<double>();
        for (var lauf = 0; lauf < LAEUFE; lauf++)
        {
            await vorbelegung.RundeWaehlenAsync(ANDERE);
            await seite.EvaluateAsync(Messhilfe.ZEIT_NEHMEN, "click");
            var geladen = seite.EvaluateAsync<double>(PLAETZE_STEHEN, PLAETZE);
            await vorbelegung.Runde(RUNDE).ClickAsync();
            waehlen.Add(await Messhilfe.Ablauf(geladen, "Runde wählen"));

            await seite.EvaluateAsync(Messhilfe.ZEIT_NEHMEN, "dblclick");
            var gesetzt = seite.EvaluateAsync<double>(PLATZIERT, 1);
            await vorbelegung.Verfuegbar.First.DblClickAsync();
            platzieren.Add(await Messhilfe.Ablauf(gesetzt, "Platzieren"));
            await vorbelegung.Entfernen.First.ClickAsync();
            await Expect(vorbelegung.Entfernen).ToHaveCountAsync(0);
        }

        Bericht(Zeile("Runde wählen bis Plätze stehen", waehlen, 1000), Zeile("Platzieren bis sichtbar", platzieren, 200));
    }

    public static bool NichtAktiv => !MessungAktiv.Aktiv;

    private static string Zeile(string name, IReadOnlyList<double> werte, double ziel) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{name}: Median {Messhilfe.Median(werte):0} ms (Ziel ≤ {ziel:0} ms, {(Messhilfe.Median(werte) <= ziel ? "erreicht" : "VERFEHLT")}); " +
            $"Einzelwerte {string.Join(", ", werte.Select(w => w.ToString("0")))}");

    private static void Bericht(params string[] zeilen)
    {
        var text = new StringBuilder().AppendLine(CultureInfo.InvariantCulture, $"Reiter „Vorbelegung“. Läufe je Messung: {LAEUFE}.");
        foreach (var zeile in zeilen) text.AppendLine(zeile);
        File.WriteAllText(Path.Combine(WebTestUmgebung.ArtefaktOrdner, "messung-vorbelegung.txt"), text.ToString());
        Console.WriteLine(text.ToString());
    }
}
