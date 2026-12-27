namespace Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

/// <summary>Ein Benutzer des Web-Servers (#847, davor #658 der Helfer-Zugang): meldet sich mit QR-Code oder PIN an, ohne
/// Kennwort. Turniere bekommt er über <see cref="Turnierzuordnung"/>. Cookie, Sitzung und Rechte verweisen nur auf die
/// <see cref="BasisEntitaet.Id"/>; sie wird nie wiederverwendet. „Benutzer“ heißt schon die angemeldete Person.</summary>
public class Benutzerkonto : BasisEntitaet
{
    public const int MAX_NAME = 100;

    /// <summary>Nur zur Anzeige, jederzeit änderbar und nicht eindeutig; leer nach dem Anonymisieren.</summary>
    public string Name { get; set; } = string.Empty;

    // Verschlüsselt statt gehasht: Der Administrator lässt den Code erneut anzeigen, und den Hash einer 8-stelligen PIN
    // probiert jeder in Sekunden durch, der eine Sicherung der Datenbank in die Hand bekommt.
    /// <summary>null nach dem Anonymisieren, wie die PIN.</summary>
    public string? SchluesselGeschuetzt { get; set; }
    public string? PinGeschuetzt { get; set; }

    /// <summary>UTC; null = gilt unbefristet.</summary>
    public DateTime? GueltigBis { get; set; }

    public bool Deaktiviert { get; set; }

    /// <summary>Darf überall alles, ohne Zuordnung zu einem Turnier.</summary>
    public bool IstAppAdministrator { get; set; }

    /// <summary>UTC; null = noch nie. Wer schon einmal da war, wird nicht mehr gelöscht, damit Verweise auf ihn gelten.</summary>
    public DateTime? LetzteAnmeldung { get; set; }

    /// <summary>Zufällige Kennung des angemeldeten Geräts; null = auf keinem angemeldet. Ein Code gilt zur selben Zeit nur
    /// auf einem Gerät.</summary>
    public string? GeraeteKennung { get; set; }

    /// <summary>Endgültig: Name und Code sind weg, die Id bleibt.</summary>
    public bool Anonymisiert { get; set; }
}
