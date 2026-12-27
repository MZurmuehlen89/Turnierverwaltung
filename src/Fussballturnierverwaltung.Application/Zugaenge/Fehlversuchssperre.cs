namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Bremst das Durchprobieren von PINs (#658 K4): je Quelle (Netzwerkadresse) und insgesamt, damit viele Geräte
/// zusammen nicht weiter kommen. Der QR-Code braucht das nicht, seine 256 Bit rät niemand, und er geht auch, während die
/// PIN gesperrt ist. Einmal je Server.</summary>
public sealed class Fehlversuchssperre(TimeProvider zeit)
{
    public const int MAX_JE_QUELLE = 5;
    public const int MAX_GESAMT = 50;
    public static readonly TimeSpan ZEITRAUM = TimeSpan.FromMinutes(5);

    private readonly List<(DateTimeOffset Zeit, string Quelle)> _versuche = [];
    private readonly Lock _sperre = new();

    /// <summary>Belegt einen Versuch, bevor die PIN geprüft wird: Sonst kämen viele gleichzeitige Anfragen durch, ehe der
    /// erste Fehlversuch zählt. Nach Erfolg <see cref="Erfolg"/> aufrufen.</summary>
    /// <returns><c>false</c>, solange die Quelle (oder alle) warten müssen.</returns>
    public bool VersuchBeginnen(string quelle)
    {
        lock (_sperre)
        {
            var jetzt = zeit.GetUtcNow();
            _versuche.RemoveAll(v => v.Zeit <= jetzt - ZEITRAUM);
            if (_versuche.Count >= MAX_GESAMT || _versuche.Count(v => v.Quelle == quelle) >= MAX_JE_QUELLE) return false;
            _versuche.Add((jetzt, quelle));
            return true;
        }
    }

    public void Erfolg(string quelle)
    {
        lock (_sperre) _versuche.RemoveAll(v => v.Quelle == quelle);
    }
}
