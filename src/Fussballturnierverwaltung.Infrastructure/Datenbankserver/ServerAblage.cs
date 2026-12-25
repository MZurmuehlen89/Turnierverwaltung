namespace Fussballturnierverwaltung.Infrastructure.Datenbankserver;

/// <summary>Die Dateien im Ordner des eigenen Datenbankservers (#52).</summary>
internal sealed record ServerAblage(string Ordner)
{
    /// <summary>Der Datenordner von PostgreSQL. Ein vorhandener wird nie überschrieben oder gelöscht.</summary>
    public string Daten => Path.Combine(Ordner, "daten");

    public string Protokoll => Path.Combine(Ordner, "server.log");
    public string Zugang => Path.Combine(Ordner, "zugang.json");
    public string Kennwortdatei => Path.Combine(Ordner, "kennwort.tmp");

    /// <summary>Jede Instanz der App, die den Server nutzt, hält sie gemeinsam geöffnet.</summary>
    public string InstanzSperre => Path.Combine(Ordner, "instanz.sperre");

    /// <summary>Exklusiv gehalten, solange eine Instanz den Server einrichtet oder startet.</summary>
    public string StartSperre => Path.Combine(Ordner, "start.sperre");
}
