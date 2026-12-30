using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Web.Anmeldung;
using Fussballturnierverwaltung.Web.Bilder;
using Fussballturnierverwaltung.Web.Components;

namespace Fussballturnierverwaltung.Web.Betrieb;

/// <summary>Reihenfolge der Prüfungen und alle Endpunkte (#658), getrennt von <c>Program</c>, damit die Tests genau diese
/// Pipeline aufbauen.</summary>
public static class WebPipeline
{
    /// <param name="statischeDateien">Manifest der statischen Dateien; nur Tests geben es an.</param>
    public static void EndpunkteEinrichten(this WebApplication app, string? statischeDateien = null)
    {
        // Schon beim Start: Einmal-Links von davor gelten nicht (AdministratorLink)
        app.Services.GetRequiredService<AdministratorLink>();

        // Ganz vorn: Auch eine Absage und eine Fehlerseite tragen sie
        app.KopfzeilenSetzen();
        if (!app.Environment.IsDevelopment()) app.UseExceptionHandler(FehlerMelden);
        // Vor allem anderen: Schon die Prüfung des Cookies fragt die Datenbank
        app.UseRateLimiter();
        app.HerkunftPruefen();
        // Ausdrücklich hier: Sonst setzt ASP.NET die Anmeldung vor die Herkunftsprüfung
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();

        // Ohne Anmeldung erreichbar, alles andere verlangt sie (AnmeldeDienste). WebZugriffTests kennt die Liste.
        app.MapStaticAssets(statischeDateien).AllowAnonymous();
        app.MapAnmeldung();

        app.MapBilder();
        app.MapOberflaechenBilder();
        app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
    }

    /// <summary>Als Text an Ort und Stelle: Eine eigene Fehlerseite verlangte selbst eine Anmeldung.</summary>
    private static void FehlerMelden(IApplicationBuilder fehler) => fehler.Run(http =>
    {
        http.Response.ContentType = "text/plain; charset=utf-8";
        return http.Response.WriteAsync("Es ist ein Fehler aufgetreten. Bitte lade die Seite neu.");
    });
}
