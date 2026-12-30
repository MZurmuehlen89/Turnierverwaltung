using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Ein Browser-Kontext mit einer Seite am Test-Server (#796): eigene Cookies und eigene Blazor-Sitzung. Die
/// Testklasse legt sie je Test an (Komposition, keine Basisklasse) und schließt sie am Ende. Tracing läuft immer; nur
/// wenn der Test fehlschlug, werden Trace und Screenshot unter <c>TestResults/webtest/&lt;Test&gt;/</c> gespeichert,
/// sonst bleibt nichts liegen (der Workflow lädt den Ordner nur bei einem Fehler hoch).</summary>
public sealed partial class BrowserSitzung : IAsyncDisposable
{
    private readonly string _belegName;
    private readonly ConcurrentQueue<string> _verstoesse = new();

    private BrowserSitzung(IBrowserContext kontext, IPage seite, string belegName)
    {
        Kontext = kontext;
        Seite = seite;
        _belegName = belegName;
    }

    public IBrowserContext Kontext { get; }

    public IPage Seite { get; }

    /// <summary>Öffnet einen neuen Kontext und die Startseite und wartet, bis die Oberfläche steht. Ohne Vorabzeichnen
    /// des Servers erscheint das Hauptfenster erst, wenn der Circuit verbunden ist, sie ist dann bedienbar.</summary>
    /// <param name="kennung">Unterscheidet mehrere Sitzungen eines Tests im Namen der Belege („a“, „b“).</param>
    /// <param name="vorbereitung">Läuft vor dem ersten Seitenaufruf, etwa um den WebSocket der Seite abzufangen.</param>
    /// <param name="abgemeldetAuf">Ohne diese Angabe als Administrator (#658) auf der Startseite; sonst ohne Anmeldung auf dieser
    /// Adresse, der Aufruf wartet dann auf die Anmeldeseite.</param>
    public static async Task<BrowserSitzung> OeffnenAsync(WebServer server, ChromiumBrowser browser, string kennung = "",
        Func<IPage, Task>? vorbereitung = null, string? abgemeldetAuf = null)
    {
        var kontext = await browser.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            // Wie auf dem Entwicklungsrechner: deutsche Kultur und Zeitzone, fester Ausschnitt
            Locale = "de-DE",
            TimezoneId = "Europe/Berlin",
            ViewportSize = new ViewportSize { Width = 1280, Height = 800 },
            BaseURL = server.Adresse.ToString(),
            StorageState = abgemeldetAuf is null ? await browser.AdministratorAsync(server) : null,
        });
        await kontext.Tracing.StartAsync(new TracingStartOptions { Screenshots = true, Snapshots = true, Sources = false });
        var seite = await kontext.NewPageAsync();
        var sitzung = new BrowserSitzung(kontext, seite, BelegName(kennung));
        kontext.Console += (_, meldung) => sitzung.RichtlinienVerstossMerken(meldung.Text);
        try
        {
            if (vorbereitung is not null) await vorbereitung(seite);
            await seite.GotoAsync(abgemeldetAuf ?? "/");
            await Assertions.Expect(seite.GetByTestId(abgemeldetAuf is null ? "Hauptfenster" : "Anmeldung.Pin")).ToBeVisibleAsync();
        }
        catch
        {
            // Scheitert schon der Start, kennt xunit den Fehler noch nicht: Belege ausdrücklich sichern
            try { await sitzung.AbschliessenAsync(fehlgeschlagen: true); }
            catch (PlaywrightException) { /* Das Sichern darf die eigentliche Ursache nicht verdecken. */ }
            throw;
        }
        return sitzung;
    }

    public async ValueTask DisposeAsync()
    {
        await AbschliessenAsync(Fehlgeschlagen());
        // #843 K7: Jede Seite, die irgendein Test öffnet, läuft ohne Verstoß gegen die Inhaltsrichtlinie
        Assert.True(_verstoesse.IsEmpty, "Verstöße gegen die Inhaltsrichtlinie:\n" + string.Join('\n', _verstoesse));
    }

    private void RichtlinienVerstossMerken(string meldung)
    {
        if (meldung.Contains("Content Security Policy", StringComparison.Ordinal)) _verstoesse.Enqueue(meldung);
    }

    private async Task AbschliessenAsync(bool fehlgeschlagen)
    {
        if (fehlgeschlagen)
        {
            var ordner = Path.Combine(WebTestUmgebung.ArtefaktOrdner, _belegName);
            Directory.CreateDirectory(ordner);
            // Der Screenshot zuerst: Nach einem geschlossenen Kontext gibt es keine Seite mehr
            if (!Seite.IsClosed)
                await Seite.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(ordner, "seite.png") });
            await Kontext.Tracing.StopAsync(new TracingStopOptions { Path = Path.Combine(ordner, "trace.zip") });
        }
        else
        {
            await Kontext.Tracing.StopAsync();
        }
        await Kontext.CloseAsync();
    }

    /// <summary>Der laufende Test ist bis hierher fehlgeschlagen (xunit v3 liefert den Stand schon im Aufräumen).</summary>
    private static bool Fehlgeschlagen() => TestContext.Current.TestState?.Result == TestResult.Failed;

    private static string BelegName(string kennung)
    {
        var name = TestContext.Current.Test?.TestDisplayName ?? "unbekannt";
        if (kennung.Length > 0) name += "." + kennung;
        return Ungueltig().Replace(name, "_");
    }

    [GeneratedRegex(@"[^\w.\-]+")]
    private static partial Regex Ungueltig();
}
