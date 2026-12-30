using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Fussballturnierverwaltung.Application.Webzugang;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Infrastructure.Webzugang;

/// <summary>Die Netzverbindung, wie Windows sie sieht (#843). Alles ohne Adminrechte.</summary>
public sealed class WindowsNetzwerk : INetzwerk, IDisposable
{
    private readonly ILogger<WindowsNetzwerk> _logger;

    public WindowsNetzwerk(ILogger<WindowsNetzwerk> logger)
    {
        _logger = logger;
        NetworkChange.NetworkAddressChanged += Melden;
    }

    public event EventHandler? Geaendert;

    public void Dispose() => NetworkChange.NetworkAddressChanged -= Melden;

    // Auf einem Hintergrund-Thread: Die Abfragen dauern, und der Router antwortet vielleicht nicht sofort
    public Task<Netzverbindung?> VerwendetAsync() => Task.Run(() =>
    {
        try
        {
            return OperatingSystem.IsWindows() ? Ermitteln() : null;
        }
        // Mitten in einem Netzwechsel: wie „kein Netz“, die nächste Prüfung sieht mehr
        catch (Exception ex) when (ex is COMException or NetworkInformationException)
        {
            _logger.LogWarning(ex, "Das Netz ließ sich nicht abfragen.");
            return null;
        }
    });

    private void Melden(object? quelle, EventArgs e) => Geaendert?.Invoke(this, EventArgs.Empty);

    [SupportedOSPlatform("windows")]
    private static Netzverbindung? Ermitteln()
    {
        if (Netzauswahl.Bevorzugt(Anschluesse()) is not { Art: { } art } adapter) return null;
        var (name, kategorie) = Einstufung(adapter.Kennung);
        return new Netzverbindung(
            name, kategorie, art, adapter.Adresse, NetzSchnittstellen.HardwareAdresse(adapter.Router));
    }

    [SupportedOSPlatform("windows")]
    private static IEnumerable<Netzadapter> Anschluesse()
    {
        var karten = NetworkInterface.GetAllNetworkInterfaces()
            .Where(k => k.OperationalStatus == OperationalStatus.Up && k.Supports(NetworkInterfaceComponent.IPv4))
            .ToDictionary(k => k.GetIPProperties().GetIPv4Properties().Index);
        foreach (var (schnittstelle, router, metrik) in NetzSchnittstellen.Standardrouten())
        {
            if (!karten.TryGetValue(schnittstelle, out var karte)) continue;
            var adresse = karte.GetIPProperties().UnicastAddresses
                .FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address;
            if (adresse is not null)
                yield return new Netzadapter(new Guid(karte.Id), NetzSchnittstellen.IstEingebaut(schnittstelle),
                    Art(karte.NetworkInterfaceType), adresse, router, metrik);
        }
    }

    private static Verbindungsart? Art(NetworkInterfaceType typ) => typ switch
    {
        NetworkInterfaceType.Wireless80211 => Verbindungsart.Wlan,
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet => Verbindungsart.Kabel,
        _ => null,
    };

    // Ohne Auskunft gilt das Netz als öffentlich: Dann wird nichts freigegeben
    [SupportedOSPlatform("windows")]
    private static (string Name, Netzkategorie Kategorie) Einstufung(Guid adapter)
    {
        var liste = (INetworkListManager)Activator.CreateInstance(Type.GetTypeFromCLSID(NetzSchnittstellen.NETZLISTE)!)!;
        try
        {
            foreach (INetworkConnection verbindung in liste.GetNetworkConnections())
            {
                if (verbindung.GetAdapterId() != adapter) continue;
                var netz = verbindung.GetNetwork();
                return (netz.GetName(), (Netzkategorie)netz.GetCategory());
            }
            return ("", Netzkategorie.Oeffentlich);
        }
        finally
        {
            Marshal.FinalReleaseComObject(liste);
        }
    }
}
