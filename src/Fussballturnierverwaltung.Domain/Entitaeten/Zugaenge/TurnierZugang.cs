using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

namespace Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

/// <summary>Zugang eines Helfers zum Web-Server (#658): ein QR-Code mit PIN als Ersatz, für ein Turnier, befristet.
/// Cookie, Sitzung und Rechte verweisen nur auf die <see cref="BasisEntitaet.Id"/>; sie wird nie wiederverwendet.</summary>
public class TurnierZugang : BasisEntitaet
{
    public const int MAX_BEZEICHNUNG = 100;

    public int TurnierInstanzId { get; set; }
    public TurnierInstanz TurnierInstanz { get; set; } = null!;

    /// <summary>Nur zur Anzeige, z. B. „Feld 1 – Anna“; jederzeit änderbar und nicht eindeutig.</summary>
    public string Bezeichnung { get; set; } = string.Empty;

    // Verschlüsselt statt gehasht: Der Administrator lässt den Code erneut anzeigen, und den Hash einer 8-stelligen PIN
    // probiert jeder in Sekunden durch, der eine Sicherung der Datenbank in die Hand bekommt.
    public string SchluesselGeschuetzt { get; set; } = string.Empty;
    public string PinGeschuetzt { get; set; } = string.Empty;

    /// <summary>UTC.</summary>
    public DateTime GueltigBis { get; set; }

    public bool Gesperrt { get; set; }

    /// <summary>Zufällige Kennung des angemeldeten Geräts; null = auf keinem angemeldet. Ein Code gilt zur selben Zeit nur
    /// auf einem Gerät.</summary>
    public string? GeraeteKennung { get; set; }
}
