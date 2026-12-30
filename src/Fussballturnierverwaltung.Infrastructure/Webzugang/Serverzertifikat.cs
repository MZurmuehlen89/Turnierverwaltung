using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Fussballturnierverwaltung.Application.Webzugang;

namespace Fussballturnierverwaltung.Infrastructure.Webzugang;

/// <summary>Das Zertifikat, mit dem sich der Web-Server im Netz ausweist (#843), aus den PEM-Dateien im
/// Zertifikatsordner. App und Web-Server lesen und prüfen es gleich.</summary>
/// <param name="Zertifikat">Mit privatem Schlüssel.</param>
/// <param name="Kette">Alle Zertifikate der Datei, für die Zwischenstellen.</param>
public sealed record Serverzertifikat(X509Certificate2 Zertifikat, X509Certificate2Collection Kette) : IDisposable
{
    public DateTime GueltigBis => Zertifikat.NotAfter;

    /// <exception cref="WebServerException">Es fehlt, ist unlesbar, gilt nicht für den Namen oder nicht jetzt; die
    /// Meldung sagt, was davon.</exception>
    public static Serverzertifikat Laden(Netzzugang netz, DateTimeOffset jetzt)
    {
        var geladen = Lesen(netz);
        if (Mangel(geladen.Zertifikat, netz.Name, jetzt.LocalDateTime) is not { } mangel) return geladen;
        geladen.Dispose();
        throw new WebServerException(mangel);
    }

    public void Dispose()
    {
        Zertifikat.Dispose();
        foreach (var teil in Kette) teil.Dispose();
    }

    private static Serverzertifikat Lesen(Netzzugang netz)
    {
        var zertifikat = Path.Combine(netz.Zertifikatsordner, netz.Name + ".crt");
        var schluessel = Path.Combine(netz.Zertifikatsordner, netz.Name + ".key");
        if (!File.Exists(zertifikat) || !File.Exists(schluessel))
            throw new WebServerException($"Für {netz.Name} gibt es kein Zertifikat in {netz.Zertifikatsordner}.");
        try
        {
            using var pem = X509Certificate2.CreateFromPemFile(zertifikat, schluessel);
            var kette = new X509Certificate2Collection();
            kette.ImportFromPemFile(zertifikat);
            // Windows braucht den Schlüssel im eigenen Speicher, einer nur aus der PEM-Datei reicht für TLS nicht
            return new Serverzertifikat(X509CertificateLoader.LoadPkcs12(pem.Export(X509ContentType.Pfx), null), kette);
        }
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
        {
            throw new WebServerException($"Das Zertifikat für {netz.Name} lässt sich nicht lesen.");
        }
    }

    private static string? Mangel(X509Certificate2 zertifikat, string name, DateTime jetzt)
    {
        var deutsch = CultureInfo.GetCultureInfo("de-DE");
        if (!zertifikat.MatchesHostname(name)) return $"Das Zertifikat gilt nicht für den Namen {name}.";
        if (jetzt > zertifikat.NotAfter)
            return $"Das Zertifikat ist am {zertifikat.NotAfter.ToString("d", deutsch)} abgelaufen.";
        return jetzt < zertifikat.NotBefore
            ? $"Das Zertifikat gilt erst ab {zertifikat.NotBefore.ToString("d", deutsch)}. Stimmt die Uhr dieses PCs?"
            : null;
    }
}
