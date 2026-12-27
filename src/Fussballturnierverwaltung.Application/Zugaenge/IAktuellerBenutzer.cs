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
    /// <exception cref="KeinZugriffException">Der angemeldete Benutzer ist kein App-Administrator.</exception>
    public static void NurAdministrator(this IAktuellerBenutzer benutzer)
    {
        if (!benutzer.Aktuell.IstAdministrator) throw new KeinZugriffException(KeinZugriffException.NUR_ADMINISTRATOR);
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
}
