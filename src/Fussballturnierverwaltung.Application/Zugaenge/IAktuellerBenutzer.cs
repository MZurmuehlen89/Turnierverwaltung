namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Der Benutzer des laufenden Vorgangs (#658). Jede Oberfläche befüllt ihn selbst: WinUI mit
/// <see cref="HostBenutzer"/>, das Web je Sitzung aus der Anmeldung.</summary>
public interface IAktuellerBenutzer
{
    /// <exception cref="NichtAngemeldetException">Es ist niemand angemeldet.</exception>
    Benutzer Aktuell { get; }
}

public static class BenutzerRechte
{
    /// <summary>Für alles, was zu keinem Turnier gehört: Stammdaten, Benutzer, Einzelspiel. Es reicht, das Recht in
    /// irgendeinem Turnier zu haben.</summary>
    /// <exception cref="KeinZugriffException">Der angemeldete Benutzer hat das Recht nirgends.</exception>
    public static void Verlangen(this IAktuellerBenutzer benutzer, Berechtigung berechtigung)
    {
        if (!benutzer.Aktuell.DarfIrgendwo(berechtigung)) throw KeinZugriffException.Fuer(berechtigung);
    }

    /// <exception cref="KeinZugriffException">Der angemeldete Benutzer hat das Recht in diesem Turnier nicht.</exception>
    public static void Verlangen(this IAktuellerBenutzer benutzer, Berechtigung berechtigung, int turnierId)
    {
        if (!benutzer.Aktuell.Darf(berechtigung, turnierId)) throw KeinZugriffException.Fuer(berechtigung);
    }
}

/// <summary>WinUI läuft nur auf dem Host, mit den Zugangsdaten der Datenbank: Wer davor sitzt, ist Administrator. Eine
/// Anmeldung dort täuschte Schutz nur vor (#658).</summary>
public sealed class HostBenutzer : IAktuellerBenutzer
{
    public Benutzer Aktuell => Benutzer.Administrator;
}

public sealed class NichtAngemeldetException() : Exception("Es ist niemand angemeldet.");

/// <summary>Der angemeldete Benutzer darf das nicht.</summary>
public sealed class KeinZugriffException(string meldung) : Exception(meldung)
{
    public const string NUR_LESEN = "Dieser Zugang darf nur lesen, Änderungen sind damit nicht möglich.";
    public const string NUR_ADMINISTRATOR = "Das darf nur der Administrator.";
    public const string NICHT_IN_DIESEM_TURNIER = "Dafür fehlt in diesem Turnier die Berechtigung.";

    public static KeinZugriffException Fuer(Berechtigung berechtigung) =>
        new(Rechtetabelle.Zu(berechtigung).Ab is null ? NUR_ADMINISTRATOR : NICHT_IN_DIESEM_TURNIER);
}
