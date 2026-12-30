using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Web.Components.Anmeldung;
using Fussballturnierverwaltung.Web.Sitzung;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Fussballturnierverwaltung.Web.Anmeldung;

/// <summary>Anmelden und Abmelden über gewöhnliche HTTP-Anfragen (#658): Ein Circuit kann kein Cookie setzen. QR-Schlüssel
/// und Einmal-Link stehen in der Adresse hinter <c>#</c>; den Teil schickt der Browser nicht mit, die Seite sendet ihn per
/// POST. So steht kein Code in einem Log.</summary>
public static class AnmeldeEndpunkte
{
    public const string ANMELDEN = "/anmelden";
    public const string ZUGANG = "/" + Zugangslink.PFAD;
    public const string ADMINISTRATOR = "/" + AdministratorLink.PFAD;
    public const string ABMELDEN = "/abmelden";

    /// <summary>Formular zum Abmelden in <c>App.razor</c>; abgeschickt von <c>turnierverwaltung.js</c>.</summary>
    public const string ABMELDE_FORMULAR = "abmelde-formular";

    /// <summary>Länger ist kein Code (#843 K5): Den längsten, den Einmal-Link, trennen Welten davon.</summary>
    public const int CODE_HOECHSTLAENGE = 512;
    private const int ANFRAGE_HOECHSTGROESSE = 8 * 1024;

    public static IEndpointRouteBuilder MapAnmeldung(this IEndpointRouteBuilder app)
    {
        var offen = app.MapGroup("").AllowAnonymous().AddEndpointFilter(NichtSpeichernNichtEinbetten)
            .AddEndpointFilter(ZuLangeCodesAbweisen)
            .WithMetadata(new RequestSizeLimitAttribute(ANFRAGE_HOECHSTGROESSE));
        offen.MapGet(ANMELDEN, (HttpContext http, [FromQuery(Name = AnmeldeHinweis.PARAMETER)] string? grund,
                [FromQuery(Name = AnmeldeHinweis.PARAMETER_ENDE)] string? bis, TimeProvider zeit) =>
            new RazorComponentResult<Anmeldeseite>(new
            {
                Hinweis = AnmeldeHinweis.Text(grund, bis, zeit.LocalTimeZone), Dunkel = IstDunkel(http)
            }));
        offen.MapPost(ANMELDEN, MitPinAsync);
        offen.MapGet(ZUGANG, Codeseite);
        offen.MapPost(ZUGANG, MitSchluesselAsync);
        offen.MapGet(ADMINISTRATOR, Codeseite);
        offen.MapPost(ADMINISTRATOR, AlsAdministratorAsync);
        app.MapPost(ABMELDEN, AbmeldenAsync);
        return app;
    }

    // ── Seiten ─────────────────────────────────────

    private static async Task<RazorComponentResult<Codeseite>> Codeseite(HttpContext http, AnmeldePruefung pruefung) =>
        new(new { Ziel = http.Request.Path.Value, Angemeldet = await WuerdeErsetztAsync(http, pruefung), Dunkel = IstDunkel(http) });

    /// <summary>Name der Anmeldung, die der Code ersetzen würde (#864). Die Seite kennt den Code nicht und fragt deshalb bei
    /// jeder Anmeldung nach. Ausnahme: Der Einmal-Link wechselt beim Administrator kein Konto.</summary>
    private static async Task<string?> WuerdeErsetztAsync(HttpContext http, AnmeldePruefung pruefung)
    {
        if (Anmeldedaten.Aus(http.User) is not { } bisher) return null;
        if (bisher.KontoId is null && http.Request.Path == ADMINISTRATOR) return null;
        return (await pruefung.PruefenAsync(http.User, http.RequestAborted)).Benutzer?.Anzeigename;
    }

    private static bool IstDunkel(HttpContext http) =>
        BrowserThemeSpeicher.AusCookie(http.Request.Cookies[BrowserThemeSpeicher.COOKIE]) == ThemeModus.Dunkel;

    private static async ValueTask<object?> NichtSpeichernNichtEinbetten(
        EndpointFilterInvocationContext kontext, EndpointFilterDelegate weiter)
    {
        var kopf = kontext.HttpContext.Response.Headers;
        kopf.CacheControl = "no-store";
        kopf["Referrer-Policy"] = "no-referrer";
        kopf.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'";
        return await weiter(kontext);
    }

    /// <summary>Vor jeder Prüfung (#843 K5): ohne Datenbank, ohne Fehlversuch, ohne Eintrag im Protokoll.</summary>
    private static ValueTask<object?> ZuLangeCodesAbweisen(EndpointFilterInvocationContext kontext, EndpointFilterDelegate weiter)
    {
        var anfrage = kontext.HttpContext.Request;
        return anfrage.HasFormContentType && anfrage.Form["code"].ToString().Length > CODE_HOECHSTLAENGE
            ? ValueTask.FromResult<object?>(TypedResults.LocalRedirect(AnmeldeHinweis.Adresse(ZugangsFehler.Unbekannt)))
            : weiter(kontext);
    }

    // ── Anmelden ───────────────────────────────────

    private static async Task<IResult> MitPinAsync(
        HttpContext http, [FromForm] string? code, Fehlversuchssperre sperre, IServiceProvider dienste)
    {
        var quelle = Netzadresse(http);
        if (sperre.VersuchBeginnen(quelle) is not { } versuch)
        {
            await ProtokollierenAsync(dienste, protokoll => protokoll.GesperrtAsync(quelle, http.RequestAborted));
            return TypedResults.LocalRedirect(AnmeldeHinweis.Adresse(AnmeldeHinweis.WARTEN));
        }
        var ergebnis = await KontoAnmeldenAsync(http, dienste,
            (anmeldung, geraet) => anmeldung.MitPinAsync(code ?? "", geraet, quelle, http.RequestAborted));
        if (ergebnis.Fehler is null) sperre.Erfolg(versuch);
        return Weiter(ergebnis);
    }

    private static async Task<IResult> MitSchluesselAsync(HttpContext http, [FromForm] string? code, IServiceProvider dienste) =>
        Weiter(await KontoAnmeldenAsync(http, dienste, 
            (anmeldung, geraet) => anmeldung.MitSchluesselAsync(code ?? "", geraet, Netzadresse(http), http.RequestAborted)));

    private static async Task<IResult> AlsAdministratorAsync(
        HttpContext http, [FromForm] string? code, AdministratorLink link, AnmeldePruefung pruefung, IServiceProvider dienste)
    {
        if (!link.Einloesen(code ?? ""))
        {
            await ProtokollierenAsync(dienste, protokoll => protokoll.AbgelehntAsync(AnmeldeWeg.AdministratorLink, null,
                "Link ungültig oder schon benutzt", new(Netzadresse(http)), http.RequestAborted));
            return TypedResults.LocalRedirect(AnmeldeHinweis.Adresse(AnmeldeHinweis.LINK));
        }
        await GeraetFreigebenAsync(http, dienste);
        // Ohne IsPersistent: endet mit dem Browser, spätestens mit dem Server
        await http.SignInAsync(pruefung.Administrator().AlsPrincipal());
        await ProtokollierenAsync(dienste, protokoll => protokoll.AngemeldetAsync(AnmeldeWeg.AdministratorLink,
            Benutzer.Administrator, new(Netzadresse(http)), false, http.RequestAborted));
        return TypedResults.LocalRedirect("/");
    }

    private static async Task<AnmeldeErgebnis> KontoAnmeldenAsync(
        HttpContext http, IServiceProvider dienste, Func<ZugangsAnmeldung, string?, Task<AnmeldeErgebnis>> anmelden)
    {
        var bisher = Anmeldedaten.Aus(http.User);
        await using var scope = dienste.ServerScopeAnlegen();
        var ergebnis = await anmelden(scope.ServiceProvider.GetRequiredService<ZugangsAnmeldung>(), bisher?.Kennung);
        if (ergebnis.Geraet is not { } geraet) return ergebnis;

        // Wechselt das Gerät zu einem anderen Benutzer, wird sein bisheriger frei
        if (bisher?.KontoId != geraet.Benutzer.KontoId) await GeraetFreigebenAsync(http, dienste);
        await http.SignInAsync(new Anmeldedaten(geraet.Geraet, geraet.Benutzer.KontoId).AlsPrincipal(),
            new AuthenticationProperties { IsPersistent = true });
        return ergebnis;
    }

    private static RedirectHttpResult Weiter(AnmeldeErgebnis ergebnis) =>
        TypedResults.LocalRedirect(ergebnis.Fehler is { } fehler ? AnmeldeHinweis.Adresse(fehler, ergebnis.AbgelaufenUtc) : "/");

    // ── Abmelden ───────────────────────────────────

    private static async Task<IResult> AbmeldenAsync(
        HttpContext http, IAntiforgery faelschungsschutz, AnmeldePruefung pruefung, IServiceProvider dienste)
    {
        // Nur aus der eigenen Seite (#843 K4). Passt der Token nicht mehr (in einem zweiten Tab neu angemeldet), lädt die
        // Startseite mit einem neuen
        if (!await faelschungsschutz.IsRequestValidAsync(http)) return TypedResults.LocalRedirect("/");
        await GeraetFreigebenAsync(http, dienste);
        // Nur wer selbst über einen Einmal-Link kam: Ein Benutzerkonto beendet nur die eigene Anmeldung
        if (Anmeldedaten.Aus(http.User) is { KontoId: null })
        {
            pruefung.AdministratorAbmelden();
            await ProtokollierenAsync(dienste, protokoll =>
                protokoll.AbgemeldetAsync(Benutzer.Administrator, new(Netzadresse(http)), CancellationToken.None));
        }
        await http.SignOutAsync();
        return TypedResults.LocalRedirect(AnmeldeHinweis.Adresse(AnmeldeHinweis.ABGEMELDET));
    }

    private static async Task GeraetFreigebenAsync(HttpContext http, IServiceProvider dienste)
    {
        if (Anmeldedaten.Aus(http.User) is not { KontoId: { } konto, Kennung: var geraet }) return;
        await using var scope = dienste.ServerScopeAnlegen();
        // Nicht abbrechbar: Auch wer den Tab gleich schließt, soll den Code freigeben
        await scope.ServiceProvider.GetRequiredService<ZugangsAnmeldung>().AbmeldenAsync(konto, geraet, Netzadresse(http), CancellationToken.None);
    }

    private static string Netzadresse(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "";

    private static async Task ProtokollierenAsync(IServiceProvider dienste, Func<AnmeldeProtokoll, Task> schreiben)
    {
        await using var scope = dienste.ServerScopeAnlegen();
        await schreiben(scope.ServiceProvider.GetRequiredService<AnmeldeProtokoll>());
    }
}
