using System.Globalization;
using System.Text;
using Microsoft.Playwright;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Schaltet die Messungen ein: <c>WEBTESTS_MESSUNG=1</c>. Nie im CI, die Zahlen hängen vom Rechner ab.</summary>
public static class MessungAktiv
{
    public static bool Aktiv => Environment.GetEnvironmentVariable("WEBTESTS_MESSUNG") == "1";

    public const string GRUND = "Messung, nur mit WEBTESTS_MESSUNG=1 und einem Release-Build (#797 K5)";
}

/// <summary>Messung der Mannschaftsseite mit dem Seed (rund 1000 Mannschaften), K5 aus #797: Menüklick bis die Liste
/// bedienbar ist (Ziel ≤ 2 s), Klick auf einen Eintrag bis das Formular gefüllt ist und Tippen in die Suche bis die Liste
/// gefiltert ist (je ≤ 200 ms). Die Zeiten kommen aus <c>performance.now()</c> im Browser: vom Ereignis (Klick bzw. Eingabe, im
/// Capture-Handler) bis zwei Bildwechsel nach dem gewünschten Zustand, also einschließlich Rundlauf zum Server, Zeichnen und
/// Anzeigen. Median aus fünf Läufen, dazu die Einzelwerte. Aufruf:
/// <code>$env:WEBTESTS_MESSUNG='1'; dotnet test --project tests/Fussballturnierverwaltung.WebTests -c Release --filter-class "*MannschaftenMessungTests"</code>
/// Das Ergebnis steht in <c>TestResults/webtest/messung-mannschaften.txt</c>. Der Speicher je Sitzung ist nur eine Information
/// (Arbeitsspeicher des Serverprozesses vor und nach fünf offenen Sitzungen, ohne GC-Lauf).</summary>
public sealed class MannschaftenMessungTests(WebServer server, ChromiumBrowser browser)
{
    private const int LAEUFE = 5;
    private const string SUCHBEGRIFF = "Bayern";

    // Der Handler nimmt nur das nächste Ereignis dieser Art (once), die Zeit steht dann in window.__t0.
    private const string ZEIT_NEHMEN =
        "art => { window.__t0 = 0; document.addEventListener(art, () => { window.__t0 = performance.now(); }, { capture: true, once: true }); }";

    private const string LISTE_BEDIENBAR = """
        erwartet => new Promise(fertig => {
            // Lange Listen sind virtualisiert: die Gesamtzahl steht in aria-setsize der gebauten Zeilen
            const zeilen = liste => { const o = liste.querySelectorAll('[role="option"]');
                return o.length === 0 ? 0 : Number(o[0].getAttribute('aria-setsize') ?? o.length); };
            const pruefen = () => {
                const liste = document.querySelector('[data-testid="Mannschaften.Liste"]');
                if (window.__t0 && liste && zeilen(liste) === erwartet)
                    requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)));
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    private const string FORMULAR_GEFUELLT = """
        name => new Promise(fertig => {
            const pruefen = () => {
                const feld = document.querySelector('[data-testid="Mannschaften.Name"]');
                if (window.__t0 && feld && feld.value === name)
                    requestAnimationFrame(() => requestAnimationFrame(() => fertig(performance.now() - window.__t0)));
                else requestAnimationFrame(pruefen);
            };
            pruefen();
        })
        """;

    [Fact(Skip = MessungAktiv.GRUND, SkipWhen = nameof(NichtAktiv), SkipType = typeof(MannschaftenMessungTests))]
    public async Task Messung_MenuklickAuswahlUndSuche()
    {
        var gesamt = await server.Datenbank.WertLesenAsync<long>("SELECT COUNT(*) FROM \"Mannschaften\"");
        var treffer = await server.Datenbank.WertLesenAsync<long>(
            "SELECT COUNT(*) FROM \"Mannschaften\" m JOIN \"Laender\" l ON l.\"Id\" = m.\"LandId\" " +
            "WHERE m.\"Name\" ILIKE @t OR m.\"Kurzname\" ILIKE @t OR l.\"Name\" ILIKE @t", ("t", $"%{SUCHBEGRIFF}%"));
        var speicherVorher = server.ArbeitsspeicherBytes;
        var offen = new List<BrowserSitzung>();
        var oeffnen = new List<double>();
        try
        {
            // Menüklick bis Liste bedienbar: je Lauf eine frische Sitzung (Circuit, Datenabruf, erstes Zeichnen)
            for (var lauf = 0; lauf < LAEUFE; lauf++)
            {
                var sitzung = await BrowserSitzung.OeffnenAsync(server, browser, $"m{lauf}");
                offen.Add(sitzung);
                var seite = sitzung.Seite;
                await seite.EvaluateAsync(ZEIT_NEHMEN, "click");
                var messung = seite.EvaluateAsync<double>(LISTE_BEDIENBAR, gesamt);
                await new MannschaftenSeite(seite).Menueeintrag.ClickAsync();
                oeffnen.Add(await messung);
            }

            var speicherNachher = server.ArbeitsspeicherBytes;
            var seite0 = offen[0].Seite;
            var mannschaften = new MannschaftenSeite(seite0);

            // Klick auf einen Eintrag bis Formular gefüllt
            var auswahl = new List<double>();
            for (var lauf = 1; lauf <= LAEUFE; lauf++)
            {
                var name = await EintragMitteAnzeigenAsync(seite0, lauf * gesamt / (LAEUFE + 1));
                await seite0.EvaluateAsync(ZEIT_NEHMEN, "click");
                var messung = seite0.EvaluateAsync<double>(FORMULAR_GEFUELLT, name);
                await mannschaften.Zeile(name).First.ClickAsync();
                auswahl.Add(await messung);
            }

            // Tippen in die Suche bis gefiltert; dazwischen zurücksetzen
            var suche = new List<double>();
            for (var lauf = 0; lauf < LAEUFE; lauf++)
            {
                await seite0.EvaluateAsync(ZEIT_NEHMEN, "input");
                var messung = seite0.EvaluateAsync<double>(LISTE_BEDIENBAR, treffer);
                await mannschaften.Feld("Suche").FillAsync(SUCHBEGRIFF);
                suche.Add(await messung);

                await seite0.EvaluateAsync(ZEIT_NEHMEN, "input");
                var zurueck = seite0.EvaluateAsync<double>(LISTE_BEDIENBAR, gesamt);
                await mannschaften.Feld("Suche").FillAsync("");
                await zurueck;
            }

            Bericht(gesamt, treffer, (oeffnen, auswahl, suche), (speicherVorher, speicherNachher));
        }
        finally
        {
            foreach (var sitzung in offen) await sitzung.DisposeAsync();
        }
    }

    /// <summary>Rollt die (virtualisierte) Liste an die Stelle und liefert den Namen einer dort gebauten Zeile.</summary>
    private static async Task<string> EintragMitteAnzeigenAsync(IPage seite, long position)
    {
        await seite.EvaluateAsync("p => { document.querySelector('[data-testid=\"Mannschaften.Liste\"]').scrollTop = p * 38; }", position);
        return await seite.EvaluateAsync<string>("""
            p => new Promise(f => { const t = () => {
              const o = [...document.querySelectorAll('[data-testid="Mannschaften.Liste"] [role="option"]')]
                .filter(z => Math.abs(Number(z.getAttribute('aria-posinset')) - p) < 5);
              const n = o[0]?.querySelector('[data-testid="Mannschaften.ListeName"]')?.textContent;
              n ? f(n) : setTimeout(t, 50); }; t(); })
            """, position);
    }

    public static bool NichtAktiv => !MessungAktiv.Aktiv;

    private static double Median(IReadOnlyList<double> werte) => werte.Order().ElementAt(werte.Count / 2);

    private static string Zeile(string name, IReadOnlyList<double> werte, double ziel) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{name}: Median {Median(werte):0} ms (Ziel ≤ {ziel:0} ms, {(Median(werte) <= ziel ? "erreicht" : "VERFEHLT")}); " +
            $"Einzelwerte {string.Join(", ", werte.Select(w => w.ToString("0")))}");

    private static void Bericht(long gesamt, long treffer, (List<double> Oeffnen, List<double> Auswahl, List<double> Suche) zeiten,
        (long Vorher, long Nachher) speicher)
    {
        var (oeffnen, auswahl, suche) = zeiten;
        var (speicherVorher, speicherNachher) = speicher;
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture,
            $"Mannschaften: {gesamt} in der Liste, Suche „{SUCHBEGRIFF}“ trifft {treffer}. Läufe je Messung: {LAEUFE}.");
        text.AppendLine(Zeile("Menüklick bis Liste bedienbar", oeffnen, 2000));
        text.AppendLine(Zeile("Klick auf Eintrag bis Formular gefüllt", auswahl, 200));
        text.AppendLine(Zeile("Tippen in die Suche bis Liste gefiltert", suche, 200));
        text.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Speicher des Servers (Information): vor {speicherVorher / 1048576.0:0.0} MB, nach {LAEUFE} offenen Sitzungen " +
            $"{speicherNachher / 1048576.0:0.0} MB, je Sitzung {(speicherNachher - speicherVorher) / 1048576.0 / LAEUFE:0.0} MB."));
        var datei = Path.Combine(WebTestUmgebung.ArtefaktOrdner, "messung-mannschaften.txt");
        File.WriteAllText(datei, text.ToString());
        Console.WriteLine(text.ToString());
    }
}
