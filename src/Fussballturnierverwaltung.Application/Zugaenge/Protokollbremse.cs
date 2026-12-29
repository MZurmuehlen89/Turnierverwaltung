namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Begrenzt, wie viele Einträge Fehlversuche ins Anmeldeprotokoll schreiben (#846): je Schlüssel und insgesamt
/// innerhalb von <see cref="Fehlversuchssperre.ZEITRAUM"/>. Einmal je Programm.</summary>
public sealed class Protokollbremse(TimeProvider zeit)
{
    public const int MAX_JE_QUELLE = 10;
    public const int MAX_GESAMT = 100;

    private readonly List<(DateTimeOffset Zeit, string Schluessel)> _eintraege = [];
    private readonly Lock _sperre = new();

    public bool Zulassen(string schluessel, int maxJeSchluessel = MAX_JE_QUELLE)
    {
        lock (_sperre)
        {
            var jetzt = zeit.GetUtcNow();
            _eintraege.RemoveAll(e => e.Zeit <= jetzt - Fehlversuchssperre.ZEITRAUM);
            if (_eintraege.Count >= MAX_GESAMT || _eintraege.Count(e => e.Schluessel == schluessel) >= maxJeSchluessel)
                return false;
            _eintraege.Add((jetzt, schluessel));
            return true;
        }
    }
}
