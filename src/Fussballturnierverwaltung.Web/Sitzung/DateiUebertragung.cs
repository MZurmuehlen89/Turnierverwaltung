namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Höchstens eine Datei-Übertragung je Sitzung zur selben Zeit (#843 K6): Blazor selbst begrenzt die Zahl der
/// Ströme nicht, jeder belegt Speicher am Server, bis er ankommt oder die Zeit abläuft. Alle Aufrufe kommen aus der
/// Sitzung, die nur einen Thread zugleich kennt.</summary>
public sealed class DateiUebertragung
{
    public const string LAEUFT_SCHON = "Es läuft schon eine Übertragung. Bitte warte, bis sie fertig ist.";

    private bool _laeuft;

    /// <returns>false, solange schon eine läuft: Dann findet die weitere nicht statt.</returns>
    public async Task<bool> AusfuehrenAsync(Func<Task> uebertragen)
    {
        if (_laeuft) return false;
        _laeuft = true;
        try
        {
            await uebertragen();
            return true;
        }
        finally
        {
            _laeuft = false;
        }
    }
}
