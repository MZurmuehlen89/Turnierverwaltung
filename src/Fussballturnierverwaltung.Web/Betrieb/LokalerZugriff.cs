using System.Net;
using System.Text.RegularExpressions;
using Fussballturnierverwaltung.Application.Webzugang;

namespace Fussballturnierverwaltung.Web.Betrieb;

/// <summary>Wer den Web-Server erreicht (#795, #843): dieser Rechner immer, das Netz nur mit Freigabe
/// (<see cref="Netzzugang"/>) und dann allein über HTTPS an einer Adresse. Drei Prüfungen, jede für sich nötig:
/// <list type="bullet">
/// <item>die <b>Adresse</b>, auf der Kestrel lauscht (<see cref="AdressFehler"/>) – sonst erreicht ihn, wer nicht
/// soll;</item>
/// <item>der <b>Host</b>-Kopf (<see cref="Konfigurieren"/>) – sonst reicht ein fremder Name, der auf diesen Rechner zeigt
/// (DNS-Rebinding);</item>
/// <item>die <b>Herkunft</b> von SignalR/WebSocket (<see cref="HerkunftPruefen"/>) – sonst baut eine fremde Webseite im
/// Browser des Nutzers eine Verbindung zu seinem Server auf.</item>
/// </list></summary>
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

    public static bool IstErlaubterHost(string? host, Netzzugang? netz = null) =>
        host is not null && (IstDieserRechner(host)
            || host.Equals(netz?.Name, StringComparison.OrdinalIgnoreCase));

    private static bool IstDieserRechner(string host) =>
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip));

    /// <summary>Legt den Host-Filter fest. Muss vor dem Aufbau der Anwendung aufgerufen werden.</summary>
    public static void Konfigurieren(IConfigurationManager konfiguration, Netzzugang? netz = null) =>
        konfiguration["AllowedHosts"] = netz is null ? ErlaubteHosts : $"{ErlaubteHosts};{netz.Name}";

    /// <returns>Die Meldung, wenn eine konfigurierte Adresse weder nur lokal noch die freigegebene ist, sonst
    /// <c>null</c>.</returns>
    public static string? AdressFehler(IConfiguration konfiguration, Netzzugang? netz = null)
    {
        // Diese beiden binden an alle Schnittstellen (ASPNETCORE_HTTP_PORTS, Docker-Voreinstellung)
        foreach (var schluessel in new[] { "HTTP_PORTS", "HTTPS_PORTS" })
            if (!string.IsNullOrWhiteSpace(konfiguration[schluessel]))
                return Meldung($"{schluessel}={konfiguration[schluessel]}");

        foreach (var adresse in KonfigurierteAdressen(konfiguration))
        {
            var treffer = AdressMuster().Match(adresse);
            if (!treffer.Success
                || (!IstDieserRechner(treffer.Groups["host"].Value) && !IstFreigegeben(adresse, netz)))
                return Meldung(adresse);
        }
        return null;
    }

    // Im Netz nur HTTPS, nur diese Adresse, nur dieser Port
    private static bool IstFreigegeben(string adresse, Netzzugang? netz) =>
        netz is not null && adresse.TrimEnd('/').Equals($"https://{netz.Adresse}:{netz.Port}", StringComparison.OrdinalIgnoreCase);

    public static IEnumerable<string> KonfigurierteAdressen(IConfiguration konfiguration) =>
        (konfiguration["urls"] ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Concat(konfiguration.GetSection("Kestrel:Endpoints").GetChildren()
                .Select(e => e["Url"]).OfType<string>().Where(u => !string.IsNullOrWhiteSpace(u)));

    private static string Meldung(string adresse) =>
        $"Die Adresse „{adresse}“ ist nicht erlaubt: Von Hand lässt sich nur localhost (127.0.0.1 oder [::1]) eintragen, " +
        "ins Netz geht der Server allein über die Freigabe unter „Web-Zugang“. Bitte die Adresse (urls, ASPNETCORE_URLS, " +
        "Kestrel:Endpoints) auf http://localhost:<Port> ändern.";

    /// <summary>Lehnt SignalR-/WebSocket-Anfragen ab, die nicht aus der eigenen Seite kommen (403). Maßgeblich ist
    /// <c>Origin</c>; ohne ihn (gewöhnliches GET) die Angabe <c>Sec-Fetch-Site</c>. Fehlt beides, wird abgelehnt (#843 K3):
    /// Ein Browser sendet an localhost und über HTTPS immer eines davon.</summary>
    public static IApplicationBuilder HerkunftPruefen(this IApplicationBuilder app)
    {
        var netz = app.ApplicationServices.GetService<Netzzugang>();
        return app.Use(async (context, weiter) =>
        {
            if (context.Request.Path.StartsWithSegments(BLAZOR_PFAD) && !KommtAusEigenerSeite(context.Request, netz))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            await weiter();
        });
    }

    private static bool KommtAusEigenerSeite(HttpRequest anfrage, Netzzugang? netz) =>
        anfrage.Headers.Origin is { Count: > 0 } herkunft
            ? IstEigeneHerkunft(herkunft.ToString(), anfrage, netz)
            : anfrage.Headers[HERKUNFTSANGABE] == "same-origin";

    private static bool IstEigeneHerkunft(string herkunft, HttpRequest anfrage, Netzzugang? netz)
    {
        if (!Uri.TryCreate(herkunft, UriKind.Absolute, out var uri)) return false;
        var eigenerPort = anfrage.Host.Port ?? (anfrage.IsHttps ? 443 : 80);
        return IstErlaubterHost(uri.Host, netz)
            && uri.Scheme == anfrage.Scheme
            && uri.Host.Equals(anfrage.Host.Host, StringComparison.OrdinalIgnoreCase)
            && uri.Port == eigenerPort;
    }
}
