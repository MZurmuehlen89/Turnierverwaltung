namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Bremst das Durchprobieren von PINs (#658 K4): je Quelle (Netzwerkadresse) und insgesamt, damit viele Geräte
/// zusammen nicht weiter kommen. Der QR-Code braucht das nicht, seine 256 Bit rät niemand, und er geht auch, während die
/// PIN gesperrt ist. Einmal je Server.</summary>
public sealed class Fehlversuchssperre(TimeProvider zeit)
{
    public const int MAX_JE_QUELLE = 5;
    /// <summary>Weit über <see cref="MAX_JE_QUELLE"/>, damit einzelne Geräte die PIN nicht für alle sperren (#843
    /// K5); bei 8 Stellen bleibt das Raten auch so aussichtslos.</summary>
    public const int MAX_GESAMT = 200;
    public static readonly TimeSpan ZEITRAUM = TimeSpan.FromMinutes(5);

    private readonly List<Versuch> _versuche = [];
    private readonly Lock _sperre = new();

    /// <summary>Belegt einen Versuch, bevor die PIN geprüft wird: Sonst kämen viele gleichzeitige Anfragen durch, ehe der
    /// erste Fehlversuch zählt. Nach Erfolg <see cref="Erfolg"/> aufrufen.</summary>
    /// <returns><c>null</c>, solange die Quelle (oder alle) warten müssen.</returns>
    public Versuch? VersuchBeginnen(string quelle)
    {
        lock (_sperre)
        {
            var jetzt = zeit.GetUtcNow();
            _versuche.RemoveAll(v => v.Zeit <= jetzt - ZEITRAUM);
            if (_versuche.Count >= MAX_GESAMT || _versuche.Count(v => v.Quelle == quelle) >= MAX_JE_QUELLE) return null;
            var versuch = new Versuch(jetzt, quelle);
            _versuche.Add(versuch);
            return versuch;
        }
    }

    /// <summary>Nimmt nur diesen einen Versuch zurück. Löschte er auch die früheren, könnte ein Helfer mit seiner eigenen
    /// PIN den Zähler immer wieder leeren und die der anderen durchprobieren.</summary>
    public void Erfolg(Versuch versuch)
    {
        lock (_sperre) _versuche.Remove(versuch);
    }

    /// <summary>Eine Klasse ohne Wertvergleich: Zwei Versuche zur selben Zeit bleiben zwei.</summary>
    public sealed class Versuch(DateTimeOffset zeit, string quelle)
    {
        internal DateTimeOffset Zeit => zeit;
        internal string Quelle => quelle;
    }
}
