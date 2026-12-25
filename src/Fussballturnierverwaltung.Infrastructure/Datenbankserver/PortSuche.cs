using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Fussballturnierverwaltung.Infrastructure.Datenbankserver;

/// <summary>Wählt den Port des eigenen Datenbankservers (#52).</summary>
public static class PortSuche
{
    /// <summary>Einer über dem Standard von PostgreSQL, damit eine vorhandene Installation ungestört bleibt.</summary>
    public const int ERSTER_PORT = 5433;
    private const int HOECHSTENS = 100;

    /// <returns>Den gespeicherten Port, solange er frei ist, sonst den ersten freien ab <see cref="ERSTER_PORT"/>.</returns>
    public static int Waehlen(int? gespeichert, Func<int, bool> istFrei) =>
        gespeichert is { } port && istFrei(port)
            ? port
            : Enumerable.Range(ERSTER_PORT, HOECHSTENS).First(istFrei);

    public static bool IstFrei(int port)
    {
        // Beides: Die Liste zeigt auch Lauscher auf anderen Adressen (neben denen Windows das Binden erlaubt), das
        // Binden auch die von Windows reservierten Bereiche.
        if (IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Any(l => l.Port == port))
            return false;
        try
        {
            using var lauscher = new TcpListener(IPAddress.Loopback, port);
            lauscher.Start();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
