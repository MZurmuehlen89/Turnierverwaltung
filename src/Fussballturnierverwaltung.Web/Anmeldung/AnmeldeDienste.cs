using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Web.Bilder;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;

namespace Fussballturnierverwaltung.Web.Anmeldung;

/// <summary>Wie oft offene Seiten ihre Anmeldung prüfen (#658 K7: höchstens 30 Sekunden).</summary>
public sealed record SitzungsPruefabstand(TimeSpan Dauer);

/// <summary>Anmeldung per Cookie (#658). Jeder Endpunkt verlangt sie, solange er sich nicht ausdrücklich ausnimmt:
/// Ein vergessener ist zu, nicht offen.</summary>
public static class AnmeldeDienste
{
    public const string COOKIE = "turnierverwaltung-anmeldung";

    /// <summary>Hält länger als jeder Zugang: Über die Gültigkeit entscheidet allein die Datenbank. Liefe das Cookie mit
    /// dem Zugang ab, stünde ein Helfer nach einer Verlängerung vor „anderes Gerät“.</summary>
    private static readonly TimeSpan _cookieDauer = TimeSpan.FromDays(400);

    private const string ZIEL = "Anmeldung.Ziel";

    public static IServiceCollection AddAnmeldung(this IServiceCollection services)
    {
        services.AddSingleton<AnmeldePruefung>();
        services.AddSingleton(new SitzungsPruefabstand(TimeSpan.FromSeconds(15)));
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(CookieEinrichten);
        // Über HTTPS auch der Cookie zum Token nur verschlüsselt (#843 K7)
        services.AddAntiforgery(optionen => optionen.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }

    private static void CookieEinrichten(CookieAuthenticationOptions optionen)
    {
        optionen.Cookie.Name = COOKIE;
        optionen.Cookie.HttpOnly = true;
        // „Secure“, sobald die Anfrage verschlüsselt kam (#843 K7); localhost bleibt HTTP
        optionen.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        // Lax statt Strict: Der QR-Code öffnet die Seite von außerhalb, sie soll dann die vorhandene Anmeldung kennen
        optionen.Cookie.SameSite = SameSiteMode.Lax;
        optionen.ExpireTimeSpan = _cookieDauer;
        optionen.SlidingExpiration = false;
        optionen.Events.OnValidatePrincipal = PruefenAsync;
        optionen.Events.OnRedirectToLogin = Abweisen;
    }

    private static async Task PruefenAsync(CookieValidatePrincipalContext kontext)
    {
        var pruefung = kontext.HttpContext.RequestServices.GetRequiredService<AnmeldePruefung>();
        var ergebnis = await pruefung.PruefenAsync(kontext.Principal, kontext.HttpContext.RequestAborted);
        if (ergebnis.Benutzer is not null) return;
        kontext.HttpContext.Items[ZIEL] = AnmeldeHinweis.Adresse(ergebnis.Fehler, ergebnis.AbgelaufenUtc);
        kontext.RejectPrincipal();
        await kontext.HttpContext.SignOutAsync();
    }

    /// <summary>Seiten führen zur Anmeldung, mit dem Grund, wenn eine Anmeldung ungültig wurde. Was kein Mensch aufruft,
    /// bekommt nur 401.</summary>
    private static Task Abweisen(RedirectContext<CookieAuthenticationOptions> kontext)
    {
        var pfad = kontext.Request.Path;
        if (pfad.StartsWithSegments("/_blazor") || pfad.StartsWithSegments(BildEndpunkt.PFAD.TrimEnd('/')))
            kontext.Response.StatusCode = StatusCodes.Status401Unauthorized;
        else
            kontext.Response.Redirect(kontext.HttpContext.Items[ZIEL] as string ?? AnmeldeEndpunkte.ANMELDEN);
        return Task.CompletedTask;
    }
}
