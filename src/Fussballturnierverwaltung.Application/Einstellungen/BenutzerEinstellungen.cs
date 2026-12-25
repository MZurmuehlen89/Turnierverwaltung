using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Einstellungen;

public class BenutzerEinstellungen
{
    public ThemeModus ThemeModus { get; set; } = ThemeModus.Hell;

    /// <summary>Ablaufprotokoll im Log (#413): Nutzeraktionen, Wechsel und Ladevorgänge mit Dauer. Standardmäßig
    /// an, weil es sporadische Fehler aufklären soll, die sich nicht auf Zuruf wiederholen lassen.</summary>
    public bool AblaufprotokollAktiv { get; set; } = true;

    public DatenbankVerbindung Datenbank { get; set; } = new();

    /// <summary>Schalter „Web-Zugang“ (#52): Ist er an, läuft der Web-Server, solange die App geöffnet ist.</summary>
    public bool WebZugangAktiv { get; set; }
}
