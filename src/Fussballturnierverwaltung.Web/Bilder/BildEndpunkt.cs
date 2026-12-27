namespace Fussballturnierverwaltung.Web.Bilder;

public static class BildEndpunkt
{
    public const string PFAD = "/bild/";

    public static string Adresse(string schluessel) => PFAD + schluessel;

    /// <summary>Bilder nach Inhalts-Hash (#797, K4). Der Schlüssel ändert sich mit dem Inhalt, daher unbegrenzt cachebar.
    /// Host- und Herkunftsprüfung (#795) greifen davor. <c>private</c>: Nur Angemeldete dürfen sie sehen (#658), also gehören
    /// sie in keinen gemeinsamen Zwischenspeicher.</summary>
    public static IEndpointRouteBuilder MapBilder(this IEndpointRouteBuilder app)
    {
        app.MapGet(PFAD + "{schluessel}", (string schluessel, BildAblage ablage, HttpContext http) =>
        {
            if (!ablage.Holen(schluessel, out var inhalt)) return Results.NotFound();
            http.Response.Headers.CacheControl = "private, max-age=31536000, immutable";
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.Bytes(inhalt, BildAblage.ContentType(inhalt));
        });
        return app;
    }
}
