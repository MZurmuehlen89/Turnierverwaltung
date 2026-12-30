using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Fussballturnierverwaltung.Tests.Webzugang;

/// <summary>Ein selbst unterschriebenes Zertifikat in den PEM-Dateien, die der Web-Server im Netz liest (#843).</summary>
internal static class TestZertifikat
{
    /// <returns>Der Fingerabdruck.</returns>
    public static string Schreiben(
        string ordner, string name, DateTimeOffset? von = null, DateTimeOffset? bis = null, string? dateiname = null)
    {
        using var schluessel = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var anfrage = new CertificateRequest($"CN={name}", schluessel, HashAlgorithmName.SHA256);
        var namen = new SubjectAlternativeNameBuilder();
        namen.AddDnsName(name);
        anfrage.CertificateExtensions.Add(namen.Build());
        using var zertifikat = anfrage.CreateSelfSigned(
            von ?? DateTimeOffset.UtcNow.AddDays(-1), bis ?? DateTimeOffset.UtcNow.AddDays(30));
        Directory.CreateDirectory(ordner);
        File.WriteAllText(Path.Combine(ordner, (dateiname ?? name) + ".crt"), zertifikat.ExportCertificatePem());
        File.WriteAllText(Path.Combine(ordner, (dateiname ?? name) + ".key"), schluessel.ExportPkcs8PrivateKeyPem());
        return zertifikat.GetCertHashString();
    }
}
