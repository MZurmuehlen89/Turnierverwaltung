namespace Fussballturnierverwaltung.Web.Bilder;

/// <summary>Bereichsbilder (#269) und App-Symbol (#808) aus der Assembly. Der Name einer Datei bleibt, ihr Inhalt kann sich
/// mit einer neuen Version ändern, daher nur eine Stunde im Browser-Cache.</summary>
public static class OberflaechenBildEndpunkt
{
    public static IEndpointRouteBuilder MapOberflaechenBilder(this IEndpointRouteBuilder app)
    {
        app.MapGet("/favicon.ico", (HttpContext http) => Liefern(http, "favicon.ico", "image/x-icon")).AllowAnonymous();
        app.MapGet("/bereiche/{name}.jpg", (HttpContext http, string name) => Liefern(http, $"bereiche/{name}.jpg", "image/jpeg"));
        return app;
    }

    private static IResult Liefern(HttpContext http, string ressource, string typ)
    {
        var inhalt = typeof(OberflaechenBildEndpunkt).Assembly.GetManifestResourceStream(ressource);
        if (inhalt is null) return Results.NotFound();
        http.Response.Headers.CacheControl = "public, max-age=3600";
        http.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.Stream(inhalt, typ);
    }
}
