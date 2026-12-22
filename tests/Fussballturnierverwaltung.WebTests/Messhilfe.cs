using System.Globalization;
using Microsoft.Playwright;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Gemeinsames der Messungen: die Zeit vom Ereignis bis zum gewünschten Zustand, gemessen mit
/// <c>performance.now()</c> im Browser.</summary>
internal static class Messhilfe
{
    /// <summary>Der Handler nimmt nur das nächste Ereignis dieser Art (once), die Zeit steht dann in window.__t0.</summary>
    public const string ZEIT_NEHMEN =
        "art => { window.__t0 = 0; document.addEventListener(art, () => { window.__t0 = performance.now(); }, { capture: true, once: true }); }";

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

    /// <summary>Löst aus und misst vom Ereignis im Browser, bis die JavaScript-Bedingung gilt.</summary>
    public static async Task<double> MessenAsync(IPage seite, string ereignis, string bedingung, Func<Task> ausloesen)
    {
        await seite.EvaluateAsync(ZEIT_NEHMEN, ereignis);
        var messung = seite.EvaluateAsync<double>(BIS_ERFUELLT, bedingung);
        await ausloesen();
        return await Ablauf(messung, bedingung);
    }

    /// <summary>JavaScript: Anzahl der Elemente mit dieser Kennung.</summary>
    public static string Anzahl(string kennung) => $"document.querySelectorAll(\"[data-testid='{kennung}']\").length";

    public static double Median(IReadOnlyList<double> werte) => werte.Order().ElementAt(werte.Count / 2);

    /// <summary>Eine Zeile des Berichts: Median, Ziel, erreicht oder nicht, Einzelwerte.</summary>
    public static string Zeile(string name, IReadOnlyList<double> werte, double ziel) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{name}: Median {Median(werte):0} ms (Ziel ≤ {ziel:0} ms, {(Median(werte) <= ziel ? "erreicht" : "VERFEHLT")}); " +
            $"Einzelwerte {string.Join(", ", werte.Select(w => w.ToString("0")))}");

    /// <summary>Eine Zeile ohne feste Grenze, für den Vergleich zweier Stände.</summary>
    public static string Zeile(string name, IReadOnlyList<double> werte) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{name}: Median {Median(werte):0} ms; Einzelwerte {string.Join(", ", werte.Select(w => w.ToString("0")))}");

    /// <summary>Begrenzt eine Messung: ein nie erfüllter Zustand soll scheitern statt hängen.</summary>
    public static async Task<double> Ablauf(Task<double> messung, string was)
    {
        try { return await messung.WaitAsync(TimeSpan.FromSeconds(20)); }
        catch (TimeoutException) { throw new TimeoutException($"Zustand nie erreicht: {was}"); }
    }
}
