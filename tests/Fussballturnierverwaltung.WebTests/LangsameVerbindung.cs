using Microsoft.Playwright;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Verbindung zum Server, deren Antworten wie in einem langsamen Netz verspätet ankommen: alles in derselben
/// Reihenfolge, nur später. Macht Fehler sichtbar, die sonst nur auf langsamen Rechnern auffallen (#805, #828).</summary>
public sealed class LangsameVerbindung
{
    public const int LANGSAM_MS = 150;

    private const int RUHE_MS = 500;

    private volatile Task _zuletzt = Task.CompletedTask;

    /// <summary>Gilt für jede Antwort, die ab jetzt eintrifft; 0 reicht sie sofort weiter.</summary>
    public int VerzoegerungMs { get; set; }

    /// <summary>Vor dem ersten Seitenaufruf aufrufen (<c>vorbereitung</c> von <see cref="BrowserSitzung.OeffnenAsync"/>):
    /// Eine schon offene Verbindung lässt sich nicht mehr abfangen.</summary>
    public Task AnschliessenAsync(IPage seite) => seite.RouteWebSocketAsync("**/_blazor**", Weiterleiten);

    /// <summary>Wartet, bis eine Weile nichts mehr vom Server kam und alles Verzögerte bei der Seite ist. Erst dann steht
    /// fest, ob eine späte Antwort das Getippte noch überschreibt: <c>Expect</c> wäre vorher schon erfüllt (#829). Das ist
    /// Ruhe auf der Leitung, kein Warten auf die Oberfläche.</summary>
    public async Task AbwartenAsync()
    {
        Task zuletzt;
        do
        {
            zuletzt = _zuletzt;
            await zuletzt;
            await Task.Delay(RUHE_MS);
        }
        while (!ReferenceEquals(zuletzt, _zuletzt));
    }

    private void Weiterleiten(IWebSocketRoute seite)
    {
        var gegenstelle = seite.ConnectToServer();
        gegenstelle.OnMessage(nachricht => _zuletzt = WeiterleitenAsync(seite, nachricht, _zuletzt, Task.Delay(VerzoegerungMs)));
    }

    private static async Task WeiterleitenAsync(IWebSocketRoute seite, IWebSocketFrame nachricht, Task davor, Task faellig)
    {
        await davor;
        await faellig;
        if (nachricht.Binary is { } daten) seite.Send(daten);
        else seite.Send(nachricht.Text!);
    }
}
