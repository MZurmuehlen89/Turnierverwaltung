using System.Net;

namespace Fussballturnierverwaltung.Application.Webzugang;

/// <summary>Wie Windows ein Netz einstuft; die Werte entsprechen <c>NLM_NETWORK_CATEGORY</c>.</summary>
public enum Netzkategorie
{
    Oeffentlich,
    Privat,
    Domaene,
}

public enum Verbindungsart
{
    Wlan,
    Kabel,
}

/// <summary>Die Verbindung, über die der PC ins Netz geht (#843).</summary>
/// <param name="Netzname">So nennt Windows das Netz.</param>
/// <param name="Adresse">Die Adresse dieses PCs darin.</param>
/// <param name="Router">Hardware-Adresse des Routers: daran erkennt die Freigabe dasselbe Netz wieder, auch wenn der PC
/// darin eine neue Adresse bekommt. <c>null</c>, wenn er sie nicht nennt.</param>
public sealed record Netzverbindung(
    string Netzname, Netzkategorie Kategorie, Verbindungsart Art, IPAddress Adresse, string? Router);

/// <summary>Ein Anschluss mit Standardroute, wie Windows ihn meldet.</summary>
/// <param name="IstEingebaut">Echte Netzwerkkarte, nicht VPN oder virtueller Switch.</param>
/// <param name="Art"><c>null</c>, wenn er weder WLAN noch Kabel ist.</param>
/// <param name="Metrik">Schnittstellen- und Routenmetrik zusammen; die kleinste bevorzugt Windows.</param>
public sealed record Netzadapter(
    Guid Kennung, bool IstEingebaut, Verbindungsart? Art, IPAddress Adresse, IPAddress Router, int Metrik);

public static class Netzauswahl
{
    /// <summary>Der Anschluss, an den sich die Freigabe bindet (#843 K18): unter den echten WLAN- und Kabelanschlüssen
    /// der, den Windows bevorzugt. VPN und virtuelle Adapter zählen nie.</summary>
    public static Netzadapter? Bevorzugt(IEnumerable<Netzadapter> adapter) =>
        adapter.Where(a => a.IstEingebaut && a.Art is not null).MinBy(a => a.Metrik);
}

/// <summary>Was die Freigabe vom Netz wissen muss (#843).</summary>
public interface INetzwerk
{
    /// <returns><c>null</c> ohne Netz.</returns>
    Task<Netzverbindung?> VerwendetAsync();

    /// <summary>Windows meldet geänderte Adressen oder Verbindungen, auf einem fremden Thread. Eine geänderte Einstufung
    /// (öffentlich, privat) meldet es so nicht.</summary>
    event EventHandler? Geaendert;
}
