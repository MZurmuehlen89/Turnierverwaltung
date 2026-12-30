using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Fussballturnierverwaltung.Application.Webzugang;

/// <summary>Die Freigabe im eigenen Netz (#843): unter welchem Namen die Geräte den Web-Server rufen, an welche Adresse
/// und welchen Port er sich bindet und wo das Zertifikat liegt. Die App gibt das dem Web-Server als
/// Umgebungsvariablen mit.</summary>
/// <param name="Name">Rechnername im Netz, z. B. <c>turnier.example.org</c>.</param>
/// <param name="Adresse">Die IPv4-Adresse der Verbindung, die Windows benutzt.</param>
/// <param name="Zertifikatsordner">Darin <c>Name.crt</c> (mit Kette) und <c>Name.key</c> im PEM-Format.</param>
public sealed record Netzzugang(string Name, IPAddress Adresse, int Port, string Zertifikatsordner)
{
    public const int STANDARDPORT = 5443;
    public const string NAME_SCHLUESSEL = "Netz:Name";
    public const string ADRESSE_SCHLUESSEL = "Netz:Adresse";
    public const string PORT_SCHLUESSEL = "Netz:Port";
    public const string ZERTIFIKATE_SCHLUESSEL = "Netz:Zertifikate";

    /// <summary>Unter dieser Adresse öffnen andere Geräte den Server.</summary>
    public Uri Url => new(string.Create(CultureInfo.InvariantCulture, $"https://{Name}:{Port}"));

    /// <summary>Für den Kindprozess; <c>__</c> steht in Umgebungsvariablen für „:“.</summary>
    public IReadOnlyDictionary<string, string> Umgebung() => new Dictionary<string, string>
    {
        [Variable(NAME_SCHLUESSEL)] = Name,
        [Variable(ADRESSE_SCHLUESSEL)] = Adresse.ToString(),
        [Variable(PORT_SCHLUESSEL)] = Port.ToString(CultureInfo.InvariantCulture),
        [Variable(ZERTIFIKATE_SCHLUESSEL)] = Zertifikatsordner,
    };

    /// <summary>Liest, was <see cref="Umgebung"/> geschrieben hat.</summary>
    /// <param name="lesen">Wert zu einem Schlüssel oder <c>null</c>.</param>
    /// <returns><c>null</c>, wenn die Angaben unvollständig oder unbrauchbar sind: kein Rechnername, keine einzelne
    /// IPv4-Adresse (<c>0.0.0.0</c> wären alle) oder kein Port.</returns>
    public static Netzzugang? Lesen(Func<string, string?> lesen)
    {
        var name = lesen(NAME_SCHLUESSEL);
        var port = STANDARDPORT;
        if (lesen(PORT_SCHLUESSEL) is { } angabe
            && !int.TryParse(angabe, NumberStyles.None, CultureInfo.InvariantCulture, out port)) return null;
        return Uri.CheckHostName(name) == UriHostNameType.Dns
            && IPAddress.TryParse(lesen(ADRESSE_SCHLUESSEL), out var adresse)
            && IstEinzelneAdresse(adresse)
            && port <= IPEndPoint.MaxPort
            && lesen(ZERTIFIKATE_SCHLUESSEL) is { Length: > 0 } ordner
                ? new Netzzugang(name!, adresse, port, ordner)
                : null;
    }

    private static bool IstEinzelneAdresse(IPAddress adresse) =>
        adresse.AddressFamily == AddressFamily.InterNetwork
        && !adresse.Equals(IPAddress.Any) && !adresse.Equals(IPAddress.Broadcast);

    private static string Variable(string schluessel) => schluessel.Replace(":", "__");
}
