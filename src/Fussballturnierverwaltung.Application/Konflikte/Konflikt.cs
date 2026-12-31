namespace Fussballturnierverwaltung.Application.Konflikte;

/// <summary>Woran jemand anderes inzwischen gearbeitet hat (#656). Beim <see cref="Spiel"/> ist es die Paarung.</summary>
public enum Konfliktgegenstand { Spiel, Ergebnis, Auslosung, Turnier }

/// <summary>Der gespeicherte Stand ist nicht mehr der, den der Nutzer beim Bearbeiten vor sich hatte (#656).</summary>
/// <param name="Geloescht">Den Datensatz gibt es nicht mehr; sonst wurde er geändert oder neu angelegt.</param>
public sealed record Konflikt(Konfliktgegenstand Gegenstand, bool Geloescht = false)
{
    /// <summary>Wer zuletzt geändert hat, wie in <c>ProtokollierteEntitaet</c>; null = unbekannt.</summary>
    public int? VonNummer { get; init; }

    /// <summary>UTC.</summary>
    public DateTime? Am { get; init; }

    /// <summary>Was jetzt gespeichert ist: das Ergebnis oder die Paarung.</summary>
    public string? Stand { get; init; }

    /// <summary>Der jetzt gespeicherte Stand des Spiels. Wer trotzdem speichern will, gibt ihn als gesehen an. Null, wo das
    /// keinen Sinn ergibt (andere Paarung, gelöschtes Spiel).</summary>
    public Spielstand? Aktuell { get; init; }
}
