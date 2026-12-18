namespace Fussballturnierverwaltung.WebTests;

/// <summary>Gemeinsames der Messungen: die Zeit vom Ereignis bis zum gewünschten Zustand, gemessen mit
/// <c>performance.now()</c> im Browser.</summary>
internal static class Messhilfe
{
    /// <summary>Der Handler nimmt nur das nächste Ereignis dieser Art (once), die Zeit steht dann in window.__t0.</summary>
    public const string ZEIT_NEHMEN =
        "art => { window.__t0 = 0; document.addEventListener(art, () => { window.__t0 = performance.now(); }, { capture: true, once: true }); }";

    public static double Median(IReadOnlyList<double> werte) => werte.Order().ElementAt(werte.Count / 2);

    /// <summary>Begrenzt eine Messung: ein nie erfüllter Zustand soll scheitern statt hängen.</summary>
    public static async Task<double> Ablauf(Task<double> messung, string was)
    {
        try { return await messung.WaitAsync(TimeSpan.FromSeconds(20)); }
        catch (TimeoutException) { throw new TimeoutException($"Zustand nie erreicht: {was}"); }
    }
}
