namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Begrenzt, wie viele Einträge Fehlversuche ins Anmeldeprotokoll schreiben (#846): je Art je Quelle und insgesamt
/// innerhalb von <see cref="Fehlversuchssperre.ZEITRAUM"/>. Jede Art (PIN, QR-Code, Link, Sperre) zählt für sich, sonst
/// verdrängten sinnlose QR-Anfragen die Einträge zu falschen PINs und Sperren. Einmal je Programm.</summary>
public sealed class Protokollbremse(TimeProvider zeit)
{
    public const int MAX_JE_QUELLE = 10;
    public const int MAX_GESAMT = 100;

    private readonly List<(DateTimeOffset Zeit, string Art, string Quelle)> _eintraege = [];
    private readonly Lock _sperre = new();

    public bool Zulassen(string art, string quelle, int maxJeQuelle = MAX_JE_QUELLE)
    {
        lock (_sperre)
        {
            var jetzt = zeit.GetUtcNow();
            _eintraege.RemoveAll(e => e.Zeit <= jetzt - Fehlversuchssperre.ZEITRAUM);
            var gleiche = _eintraege.Where(e => e.Art == art).ToList();
            if (gleiche.Count >= MAX_GESAMT || gleiche.Count(e => e.Quelle == quelle) >= maxJeQuelle) return false;
            _eintraege.Add((jetzt, art, quelle));
            return true;
        }
    }
}
