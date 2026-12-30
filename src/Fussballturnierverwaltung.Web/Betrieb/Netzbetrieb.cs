using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Infrastructure.Webzugang;

namespace Fussballturnierverwaltung.Web.Betrieb;

/// <summary>Richtet den Web-Server für die Freigabe im Netz ein (#843): zusätzlich zu localhost genau eine Adresse, nur
/// mit HTTPS. Ohne Angaben unter <c>Netz</c> bleibt alles auf localhost.</summary>
public static class Netzbetrieb
{
    private const string NUR_LOKAL = "http://localhost:5080";

    /// <summary>Vor dem Aufbau der Anwendung aufrufen; legt auch die erlaubten Hostnamen fest.</summary>
    /// <returns>Die Meldung, warum der Server nicht starten darf, sonst <c>null</c>.</returns>
    public static string? Einrichten(WebApplicationBuilder builder, TimeProvider zeit)
    {
        LokalerZugriff.Konfigurieren(builder.Configuration);
        if (string.IsNullOrWhiteSpace(builder.Configuration[Netzzugang.NAME_SCHLUESSEL])) return null;
        if (Netzzugang.Lesen(schluessel => builder.Configuration[schluessel]) is not { } netz)
            return "Die Freigabe im Netz ist unvollständig eingetragen: Sie braucht einen Rechnernamen, genau eine "
                + "IPv4-Adresse, einen Port und den Ordner mit dem Zertifikat.";
        // Sie verdrängten die Adresse der Freigabe, der Server lauschte dann unbemerkt nicht im Netz
        if (builder.Configuration.GetSection("Kestrel:Endpoints").GetChildren().Any())
            return "Mit der Freigabe im Netz dürfen keine „Kestrel:Endpoints“ eingetragen sein.";
        try
        {
            MitHttps(builder, netz, Serverzertifikat.Laden(netz, zeit.GetUtcNow()));
            return null;
        }
        catch (WebServerException fehler)
        {
            return fehler.Message;
        }
    }

    private static void MitHttps(WebApplicationBuilder builder, Netzzugang netz, Serverzertifikat zertifikat)
    {
        LokalerZugriff.Konfigurieren(builder.Configuration, netz);
        // Als Adressen und nicht über Kestrels Listen: Sonst gälte die Angabe zu localhost nicht mehr
        var lokal = builder.Configuration[WebHostDefaults.ServerUrlsKey] is { Length: > 0 } urls ? urls : NUR_LOKAL;
        builder.WebHost.UseUrls($"{lokal};https://{netz.Adresse}:{netz.Port}");
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.ConfigureHttpsDefaults(https =>
        {
            https.ServerCertificate = zertifikat.Zertifikat;
            https.ServerCertificateChain = zertifikat.Kette;
        }));
        // Für die Prüfungen der Pipeline. Das Zertifikat bleibt, solange der Server läuft.
        builder.Services.AddSingleton(netz);
    }
}
