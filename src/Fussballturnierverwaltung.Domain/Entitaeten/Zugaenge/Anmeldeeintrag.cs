using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

/// <summary>Ein Eintrag im Anmeldeprotokoll (#846). Er steht für sich: Nummer und Name ohne Fremdschlüssel, damit er das
/// Löschen des Benutzers überlebt und nicht sperrt. Nie PIN, QR-Schlüssel oder Einmal-Link.</summary>
public class Anmeldeeintrag : BasisEntitaet
{
    public const int MAX_NETZADRESSE = 64;
    public const int MAX_GRUND = 100;

    /// <summary>So viele Zeichen der Gerätekennung: genug, um Geräte zu unterscheiden, zu wenig, um eines nachzuahmen.</summary>
    public const int GERAET_ZEICHEN = 8;

    public DateTime ZeitUtc { get; set; }
    public AnmeldeEreignis Ereignis { get; set; }
    public AnmeldeWeg? Weg { get; set; }

    /// <summary>Id des Benutzers; null beim Administrator und bei unbekanntem Code.</summary>
    public int? BenutzerNummer { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Netzadresse { get; set; } = string.Empty;
    public string Geraet { get; set; } = string.Empty;

    /// <summary>Das Gerät wurde bei dieser Anmeldung neu an den Benutzer gebunden.</summary>
    public bool NeuesGeraet { get; set; }

    /// <summary>Warum abgelehnt, sonst leer.</summary>
    public string Grund { get; set; } = string.Empty;

    public static string AnonymerName(int nummer) => $"Anonymisiert #{nummer}";

    /// <summary>Beim Anonymisieren und Löschen: Zeit, Ereignis und Nummer bleiben.</summary>
    public void Anonymisieren()
    {
        Name = AnonymerName(BenutzerNummer!.Value);
        Netzadresse = Geraet = string.Empty;
    }
}
