using Microsoft.Playwright;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Verbindung zum Server, deren Antworten wie in einem langsamen Netz verspätet ankommen: alles in derselben
/// Reihenfolge, nur später. Macht Fehler sichtbar, die sonst nur auf langsamen Rechnern auffallen (#805, #828).</summary>
public sealed class LangsameVerbindung
{
    public const int LANGSAM_MS = 150;

    /// <summary>Gilt für jede Antwort, die ab jetzt eintrifft; 0 reicht sie sofort weiter.</summary>
    public int VerzoegerungMs { get; set; }

    /// <summary>Vor dem ersten Seitenaufruf aufrufen (<c>vorbereitung</c> von <see cref="BrowserSitzung.OeffnenAsync"/>):
    /// Eine schon offene Verbindung lässt sich nicht mehr abfangen.</summary>
    public Task AnschliessenAsync(IPage seite) => seite.RouteWebSocketAsync("**/_blazor**", Weiterleiten);

    private void Weiterleiten(IWebSocketRoute seite)
    {
        var gegenstelle = seite.ConnectToServer();
        var zuletzt = Task.CompletedTask;
        gegenstelle.OnMessage(nachricht => zuletzt = WeiterleitenAsync(seite, nachricht, zuletzt, Task.Delay(VerzoegerungMs)));
    }

    private static async Task WeiterleitenAsync(IWebSocketRoute seite, IWebSocketFrame nachricht, Task davor, Task faellig)
    {
        await davor;
        await faellig;
        if (nachricht.Binary is { } daten) seite.Send(daten);
        else seite.Send(nachricht.Text!);
    }
}
