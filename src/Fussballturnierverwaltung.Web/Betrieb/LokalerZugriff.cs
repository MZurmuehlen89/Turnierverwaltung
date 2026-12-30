using System.Net;
using System.Text.RegularExpressions;

namespace Fussballturnierverwaltung.Web.Betrieb;

/// <summary>Der Web-Server ist vorerst nur von diesem Rechner aus erreichbar (#795, K6 aus #611): Die Anmeldung gibt es
/// (#658), Rechte je Rolle (#659) und Verschlüsselung (#837) fehlen noch. Drei Prüfungen, jede für sich nötig:
/// <list type="bullet">
/// <item>die <b>Adresse</b>, auf der Kestrel lauscht (<see cref="AdressFehler"/>) – sonst erreicht ihn das Netz;</item>
/// <item>der <b>Host</b>-Kopf (<see cref="Konfigurieren"/>) – sonst reicht ein fremder Name, der auf 127.0.0.1 zeigt
/// (DNS-Rebinding);</item>
/// <item>die <b>Herkunft</b> von SignalR/WebSocket (<see cref="HerkunftPruefen"/>) – sonst baut eine fremde Webseite im
/// Browser des Nutzers eine Verbindung zu seinem lokalen Server auf.</item>
/// </list>
/// Der Netzzugang (#657) stellt nur <see cref="ErlaubteHosts"/> und die Adressregel um.</summary>
public static partial class LokalerZugriff
{
    /// <summary>Die Namen, unter denen der Server erreichbar ist – im Code festgelegt, damit eine Umgebungsvariable
    /// <c>AllowedHosts</c> die Prüfung nicht aufweichen kann.</summary>
    public const string ErlaubteHosts = "localhost;127.0.0.1;[::1]";

    private const string BLAZOR_PFAD = "/_blazor";
    private const string HERKUNFTSANGABE = "Sec-Fetch-Site";

    [GeneratedRegex(@"^(?:[a-z][a-z0-9+.-]*://)?(?<host>\[[^\]]+\]|[^:/]+)(?::(?<port>\d+|\*))?(?:/.*)?$",
        RegexOptions.IgnoreCase)]
    private static partial Regex AdressMuster();

    public static bool IstErlaubterHost(string? host) =>
        host is not null && (host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip)));

    /// <summary>Legt den Host-Filter fest. Muss vor dem Aufbau der Anwendung aufgerufen werden.</summary>
    public static void Konfigurieren(IConfigurationManager konfiguration) =>
        konfiguration["AllowedHosts"] = ErlaubteHosts;

    /// <returns>Die Meldung, wenn eine konfigurierte Adresse nicht nur lokal ist, sonst <c>null</c>.</returns>
    public static string? AdressFehler(IConfiguration konfiguration)
    {
        // Diese beiden binden an alle Schnittstellen (ASPNETCORE_HTTP_PORTS, Docker-Voreinstellung)
        foreach (var schluessel in new[] { "HTTP_PORTS", "HTTPS_PORTS" })
            if (!string.IsNullOrWhiteSpace(konfiguration[schluessel]))
                return Meldung($"{schluessel}={konfiguration[schluessel]}");

        foreach (var adresse in KonfigurierteAdressen(konfiguration))
        {
            var treffer = AdressMuster().Match(adresse);
            if (!treffer.Success || !IstErlaubterHost(treffer.Groups["host"].Value))
                return Meldung(adresse);
        }
        return null;
    }

    public static IEnumerable<string> KonfigurierteAdressen(IConfiguration konfiguration) =>
        (konfiguration["urls"] ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Concat(konfiguration.GetSection("Kestrel:Endpoints").GetChildren()
                .Select(e => e["Url"]).OfType<string>().Where(u => !string.IsNullOrWhiteSpace(u)));

    private static string Meldung(string adresse) =>
        $"Die Adresse „{adresse}“ ist nicht erlaubt: Der Server lauscht vorerst nur auf localhost (127.0.0.1 oder [::1]), " +
        "weil der Zugang über das Netz noch nicht abgesichert ist. Bitte die Adresse (urls, ASPNETCORE_URLS, Kestrel:Endpoints) auf " +
        "http://localhost:<Port> ändern.";

    /// <summary>Lehnt SignalR-/WebSocket-Anfragen ab, die nicht aus der eigenen Seite kommen (403). Maßgeblich ist
    /// <c>Origin</c>; ohne ihn (gewöhnliches GET) die Angabe <c>Sec-Fetch-Site</c>. Fehlt beides, wird abgelehnt (#843 K3):
    /// Ein Browser sendet an localhost und über HTTPS immer eines davon.</summary>
    public static IApplicationBuilder HerkunftPruefen(this IApplicationBuilder app) =>
        app.Use(async (context, weiter) =>
        {
            if (context.Request.Path.StartsWithSegments(BLAZOR_PFAD) && !KommtAusEigenerSeite(context.Request))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            await weiter();
        });

    private static bool KommtAusEigenerSeite(HttpRequest anfrage) =>
        anfrage.Headers.Origin is { Count: > 0 } herkunft
            ? IstEigeneHerkunft(herkunft.ToString(), anfrage)
            : anfrage.Headers[HERKUNFTSANGABE] == "same-origin";

    private static bool IstEigeneHerkunft(string herkunft, HttpRequest anfrage)
    {
        if (!Uri.TryCreate(herkunft, UriKind.Absolute, out var uri)) return false;
        var eigenerPort = anfrage.Host.Port ?? (anfrage.IsHttps ? 443 : 80);
        return IstErlaubterHost(uri.Host)
            && uri.Scheme == anfrage.Scheme
            && uri.Host.Equals(anfrage.Host.Host, StringComparison.OrdinalIgnoreCase)
            && uri.Port == eigenerPort;
    }
}
