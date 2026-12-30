using System.Security.Cryptography;

namespace Fussballturnierverwaltung.Web.Betrieb;

/// <summary>Kopfzeilen jeder Antwort (#843 K7): Die Inhaltsrichtlinie lässt nur Eigenes laden und ausführen, die Seite
/// lässt sich nirgends einbetten, der Browser rät keinen Dateityp, und über HTTPS bleibt er dabei (HSTS).</summary>
public static class Kopfzeilen
{
    private const string NONCE = "Kopfzeilen.Nonce";
    private const string EIN_JAHR = "max-age=31536000";

    /// <summary><c>style-src</c> braucht <c>'unsafe-inline'</c>: MudBlazor und unsere Bauteile setzen
    /// <c>style</c>-Attribute. Die Import-Map ist das einzige Skript in der Seite selbst, erlaubt über den Einmalwert.
    /// <c>data:</c> trägt den QR-Code.</summary>
    private const string RICHTLINIE =
        "default-src 'self'; script-src 'self' 'nonce-{0}'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; " +
        "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    public static IApplicationBuilder KopfzeilenSetzen(this IApplicationBuilder app) =>
        app.Use((context, weiter) =>
        {
            var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            context.Items[NONCE] = nonce;
            // Erst beim Senden: Die Fehlerbehandlung verwirft sonst alles bis dahin Gesetzte, und was Blazor selbst zum
            // Einbetten schreibt, gilt hier nicht
            context.Response.OnStarting(() =>
            {
                Setzen(context, nonce);
                return Task.CompletedTask;
            });
            return weiter(context);
        });

    /// <returns>Der Einmalwert dieser Antwort, für das eine Skript in der Seite.</returns>
    public static string? Nonce(HttpContext? http) => http?.Items[NONCE] as string;

    private static void Setzen(HttpContext context, string nonce)
    {
        var kopf = context.Response.Headers;
        kopf.ContentSecurityPolicy = string.Format(System.Globalization.CultureInfo.InvariantCulture, RICHTLINIE, nonce);
        kopf.XContentTypeOptions = "nosniff";
        if (context.Request.IsHttps) kopf.StrictTransportSecurity = EIN_JAHR;
    }
}
