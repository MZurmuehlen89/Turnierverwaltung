namespace Fussballturnierverwaltung.Application.Einstellungen;

/// <summary>
/// Ablageort für Einstellungen und Logs. Standard ist <c>%APPDATA%\Turnierverwaltung</c>. Die Umgebungsvariable
/// <see cref="UMGEBUNGSVARIABLE"/> lenkt ihn um, damit automatisierte GUI-Tests weder die Einstellungen noch das
/// Log des Nutzers berühren (#518, #494).
/// </summary>
public static class Datenpfade
{
    public const string UMGEBUNGSVARIABLE = "TURNIERVERWALTUNG_DATENPFAD";

    public static string Basis { get; } = BasisErmitteln(
        Environment.GetEnvironmentVariable(UMGEBUNGSVARIABLE),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    public static string Logs => Path.Combine(Basis, "logs");

    /// <summary>Ablage der Datenbanksicherungen (#43).</summary>
    public static string Sicherungen => Path.Combine(Basis, "sicherungen");

    /// <summary>Schlüsselring für Zugänge und Anmelde-Cookies (#658), gemeinsam für App und Web-Server.</summary>
    public static string Schluessel => Path.Combine(Basis, "schluessel");

    /// <summary>Zertifikate für die Freigabe im Netz (#843).</summary>
    public static string Zertifikate => Path.Combine(Basis, "zertifikate");

    /// <summary>Ablage des eigenen Datenbankservers (#52). Unter <c>%LOCALAPPDATA%</c> statt <c>%APPDATA%</c>: Eine
    /// Datenbank darf nicht mit einem Roaming-Profil wandern. Mit umgelenktem Datenpfad liegt sie darunter.</summary>
    public static string Datenbankserver { get; } = DatenbankserverErmitteln(
        Environment.GetEnvironmentVariable(UMGEBUNGSVARIABLE),
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

    public static string DatenbankserverErmitteln(string? ueberschreibung, string lokaleAnwendungsdaten) =>
        Path.Combine(BasisErmitteln(ueberschreibung, lokaleAnwendungsdaten), "datenbankserver");

    public static string BasisErmitteln(string? ueberschreibung, string anwendungsdatenOrdner) =>
        string.IsNullOrWhiteSpace(ueberschreibung)
            ? Path.Combine(anwendungsdatenOrdner, "Turnierverwaltung")
            : Path.GetFullPath(ueberschreibung.Trim());
}
