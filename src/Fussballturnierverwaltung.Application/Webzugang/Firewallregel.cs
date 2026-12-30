using System.Globalization;

namespace Fussballturnierverwaltung.Application.Webzugang;

/// <summary>Eine Regel der Windows-Firewall.</summary>
/// <param name="Protokoll">IP-Protokollnummer: 6 = TCP, 256 = jedes.</param>
/// <param name="Ports">Wie Windows sie nennt: <c>*</c>, <c>5443</c> oder <c>80,5000-6000</c>.</param>
/// <param name="Profile">Bitfeld der Netzprofile: 2 = privat.</param>
public sealed record Firewallregel(
    string Programm, bool Aktiv, bool Eingehend, bool Erlaubt, int Protokoll, string Ports, int Profile);

public static class Firewallpruefung
{
    private const int TCP = 6;
    private const int JEDES_PROTOKOLL = 256;
    private const int PRIVATES_PROFIL = 2;

    /// <summary>Kommen andere Geräte in einem privaten Netz bis zum Programm? Eine Sperrregel geht jeder Erlaubnis vor –
    /// Windows legt eine an, wenn jemand seine Rückfrage beim ersten Lauschen abbricht.</summary>
    public static bool LaesstDurch(IEnumerable<Firewallregel> regeln, string programm, int port)
    {
        var treffende = regeln.Where(r => Betrifft(r, programm, port)).ToList();
        return treffende.Count > 0 && treffende.TrueForAll(r => r.Erlaubt);
    }

    private static bool Betrifft(Firewallregel regel, string programm, int port) =>
        regel.Aktiv && regel.Eingehend
        && regel.Programm.Equals(programm, StringComparison.OrdinalIgnoreCase)
        && regel.Protokoll is TCP or JEDES_PROTOKOLL
        && (regel.Profile & PRIVATES_PROFIL) != 0
        && regel.Ports.Split(',').Any(bereich => Enthaelt(bereich.Trim(), port));

    private static bool Enthaelt(string bereich, int port)
    {
        if (bereich == "*") return true;
        var grenzen = bereich.Split('-');
        return int.TryParse(grenzen[0], NumberStyles.None, CultureInfo.InvariantCulture, out var von)
            && int.TryParse(grenzen[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var bis)
            && port >= von && port <= bis;
    }
}

/// <summary>Die Firewall-Regel für den Web-Server (#843).</summary>
public interface IFirewall
{
    Task<bool> LaesstDurchAsync(int port);

    /// <summary>Legt die Regel an: nur dieses Programm, dieser Port, privates Netz, eigenes Subnetz. Windows fragt nach
    /// Adminrechten.</summary>
    /// <returns><c>false</c>, wenn das abgebrochen wurde oder nicht gelang.</returns>
    Task<bool> FreigebenAsync(int port);
}
