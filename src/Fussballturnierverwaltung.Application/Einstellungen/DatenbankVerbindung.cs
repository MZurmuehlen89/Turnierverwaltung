namespace Fussballturnierverwaltung.Application.Einstellungen;

/// <summary>Verbindung zur PostgreSQL-Datenbank (#49), einstellbar auf der Seite „Datenbankwartung“ und im
/// Startfenster bei einem Verbindungsfehler. Die Vorgaben passen zu <c>build/PostgreSQL-Einrichten.ps1</c>.</summary>
public class DatenbankVerbindung
{
    public string Server { get; set; } = "localhost";
    public int Port { get; set; } = 5432;
    public string Datenbank { get; set; } = "turnierverwaltung";
    public string Benutzer { get; set; } = "turnierverwaltung";

    /// <summary>Kennwort, für den Windows-Benutzer verschlüsselt (Base64). <c>null</c>: keins gespeichert – dann sucht
    /// PostgreSQL es in seiner Kennwortdatei (pgpass.conf), wo das Einrichtungsskript es ablegt.</summary>
    public string? KennwortVerschluesselt { get; set; }

    /// <summary>Der Server gehört zur App (#52): Nur dann startet und beendet sie ihn.</summary>
    public bool EigenerServer { get; set; }

    /// <summary>Noch nichts eingestellt: die Vorgaben oben, ohne Kennwort und ohne eigenen Server. Nur dann bietet das
    /// Startfenster die Einrichtung an (#52).</summary>
    public bool IstVoreinstellung()
    {
        if (EigenerServer || KennwortVerschluesselt is not null) return false;
        var vorgabe = new DatenbankVerbindung();
        return (Server, Port, Datenbank, Benutzer) == (vorgabe.Server, vorgabe.Port, vorgabe.Datenbank, vorgabe.Benutzer);
    }
}
