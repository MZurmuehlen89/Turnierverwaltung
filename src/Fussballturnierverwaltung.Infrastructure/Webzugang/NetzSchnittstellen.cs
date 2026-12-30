using System.Collections;
using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Fussballturnierverwaltung.Infrastructure.Webzugang;

/// <summary>Die Windows-Aufrufe für <see cref="WindowsNetzwerk"/>.</summary>
[SupportedOSPlatform("windows")]
internal static class NetzSchnittstellen
{
    private const int ROUTENZEILE = 14 * sizeof(int); // MIB_IPFORWARDROW
    private const int ZIEL = 0, MASKE = 4, NAECHSTER = 12, SCHNITTSTELLE = 16, METRIK = 36;
    private const int ECHTE_HARDWARE = 1;

    public static readonly Guid NETZLISTE = new("DCB00C01-570F-4A9B-8D69-199FDBA5723B");

    /// <summary>Die IPv4-Standardrouten. Die Metrik enthält die der Schnittstelle schon.</summary>
    public static IEnumerable<(int Schnittstelle, IPAddress Router, int Metrik)> Standardrouten()
    {
        uint groesse = 0;
        _ = GetIpForwardTable(IntPtr.Zero, ref groesse, false);
        var tabelle = Marshal.AllocHGlobal((int)groesse);
        try
        {
            if (GetIpForwardTable(tabelle, ref groesse, false) != 0) yield break;
            var anzahl = Marshal.ReadInt32(tabelle);
            for (var i = 0; i < anzahl; i++)
            {
                var zeile = sizeof(int) + i * ROUTENZEILE;
                int Feld(int versatz) => Marshal.ReadInt32(tabelle, zeile + versatz);
                if (Feld(ZIEL) == 0 && Feld(MASKE) == 0)
                    yield return (Feld(SCHNITTSTELLE), new IPAddress((uint)Feld(NAECHSTER)), Feld(METRIK));
            }
        }
        finally
        {
            Marshal.FreeHGlobal(tabelle);
        }
    }

    /// <summary>Eine echte Netzwerkkarte – VPN, virtuelle Switches und Filter sind keine.</summary>
    public static bool IstEingebaut(int schnittstelle)
    {
        var zeile = new Schnittstellenzeile { Nummer = (uint)schnittstelle };
        return GetIfEntry2(ref zeile) == 0 && (zeile.Merkmale & ECHTE_HARDWARE) != 0;
    }

    /// <returns>Die Hardware-Adresse zu einer Adresse im eigenen Netz oder <c>null</c>.</returns>
    public static string? HardwareAdresse(IPAddress adresse)
    {
        var bytes = new byte[6];
        var laenge = bytes.Length;
        return SendARP(BitConverter.ToUInt32(adresse.GetAddressBytes()), 0, bytes, ref laenge) == 0 && laenge > 0
            ? Convert.ToHexString(bytes, 0, laenge)
            : null;
    }

    // MIB_IF_ROW2: nur die beiden Felder, die gebraucht werden
    [StructLayout(LayoutKind.Explicit, Size = 1352)]
    private struct Schnittstellenzeile
    {
        [FieldOffset(8)] public uint Nummer;
        [FieldOffset(1152)] public byte Merkmale;
    }

    [DllImport("iphlpapi.dll")]
    private static extern uint GetIfEntry2(ref Schnittstellenzeile zeile);

    [DllImport("iphlpapi.dll")]
    private static extern uint GetIpForwardTable(IntPtr tabelle, ref uint groesse, bool sortiert);

    [DllImport("iphlpapi.dll")]
    private static extern uint SendARP(uint ziel, uint quelle, byte[] adresse, ref int laenge);
}

// Der „Network List Manager“: nur er kennt Name und Einstufung eines Netzes. Die Reihenfolge der Mitglieder ist die der
// Windows-Schnittstellen und darf sich nicht ändern; spätes Binden (dynamic) kommt an die Adapterkennung nicht heran.
#pragma warning disable S1144, S3251 // Mitglieder, die nur ihren Platz halten

[ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetworkListManager
{
    IEnumerable GetNetworks(int auswahl);
    object GetNetwork(Guid kennung);
    IEnumerable GetNetworkConnections();
}

[ComImport, Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetworkConnection
{
    INetwork GetNetwork();
    bool IsConnectedToInternet { get; }
    bool IsConnected { get; }
    int GetConnectivity();
    Guid GetConnectionId();
    Guid GetAdapterId();
}

[ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
internal interface INetwork
{
    [return: MarshalAs(UnmanagedType.BStr)] string GetName();
    void SetName(string name);
    [return: MarshalAs(UnmanagedType.BStr)] string GetDescription();
    void SetDescription(string beschreibung);
    Guid GetNetworkId();
    int GetDomainType();
    IEnumerable GetNetworkConnections();
    void GetTimeCreatedAndConnected(out uint a, out uint b, out uint c, out uint d);
    bool IsConnectedToInternet { get; }
    bool IsConnected { get; }
    int GetConnectivity();
    int GetCategory();
}
#pragma warning restore S1144, S3251
