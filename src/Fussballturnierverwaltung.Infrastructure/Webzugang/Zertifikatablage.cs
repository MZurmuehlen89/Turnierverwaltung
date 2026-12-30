using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Application.Webzugang;

namespace Fussballturnierverwaltung.Infrastructure.Webzugang;

/// <summary>Name und Zertifikat der Freigabe (#843): der Name aus den Einstellungen, die Dateien im Datenordner.</summary>
public sealed class Zertifikatablage(EinstellungenService einstellungen, string ordner) : IZertifikatAblage
{
    public Zertifikatsstand Lesen()
    {
        var name = einstellungen.Laden().NetzName;
        return string.IsNullOrWhiteSpace(name)
            ? new Zertifikatsstand(null, ordner, null)
            : new Zertifikatsstand(name, ordner, Ablauf(name));
    }

    private DateTime? Ablauf(string name)
    {
        var zertifikat = Path.Combine(ordner, name + ".crt");
        if (!File.Exists(zertifikat) || !File.Exists(Path.Combine(ordner, name + ".key"))) return null;
        try
        {
            using var geladen = X509CertificateLoader.LoadCertificateFromFile(zertifikat);
            return geladen.NotAfter;
        }
        // Auch gerade gesperrt, etwa mitten in einer Erneuerung
        catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
