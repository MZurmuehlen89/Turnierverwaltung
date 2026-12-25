namespace Fussballturnierverwaltung.Application.Einstellungen;

/// <summary>Die Schritte der Einrichtung des eigenen Datenbankservers (#52), in dieser Reihenfolge.</summary>
public enum EinrichtungsSchritt
{
    Datenbankordner,
    ServerStart,
    Datenbank,
    Grunddaten
}

/// <summary>Der eigene Datenbankserver ließ sich nicht einrichten oder starten; der Text ist für den Nutzer
/// bestimmt.</summary>
public class DatenbankEinrichtungException(string meldung) : Exception(meldung);

/// <summary>Der eigene Datenbankserver auf diesem PC (#52): mitgelieferte PostgreSQL-Programme, die nur laufen,
/// solange die App geöffnet ist.</summary>
public interface IDatenbankEinrichtung
{
    /// <summary>Liegen die PostgreSQL-Programme bereit? Ohne sie gibt es keinen eigenen Server.</summary>
    bool IstMoeglich { get; }

    /// <summary>Richtet den eigenen Server ein, speichert die Verbindung und legt die Grunddaten an. Wiederholbar: Was
    /// schon erledigt ist, bleibt. <paramref name="fortschritt"/> meldet jeden Schritt, bevor er beginnt.</summary>
    Task EinrichtenAsync(IProgress<EinrichtungsSchritt>? fortschritt = null, CancellationToken ct = default);

    /// <summary>Beim Programmstart mit eigener Verbindung: den eingerichteten Server starten oder den laufenden
    /// übernehmen.</summary>
    Task StartenAsync(CancellationToken ct = default);

    /// <summary>Beim Beenden: den Server stoppen, wenn keine zweite Instanz der App ihn nutzt. Ohne vorheriges
    /// Einrichten oder Starten geschieht nichts. Scheitert das Stoppen, wird es nur protokolliert.</summary>
    Task BeendenAsync(CancellationToken ct = default);
}
