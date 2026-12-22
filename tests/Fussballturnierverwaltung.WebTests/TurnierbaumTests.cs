using FluentAssertions;
using Microsoft.Playwright;
using static Fussballturnierverwaltung.WebTests.TurnierbaumTurniere;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Turnierbaum im Browser (#804, K1, K3 bis K7, K9): Blättern, Lage des Spiels um Platz 3, Gesamtübersicht mit
/// Zoom, Kartenmenü und Turniersieger. Die Kartenformen und Zustände prüfen die bUnit-Tests.</summary>
public sealed class TurnierbaumTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    // Karten stehen auf gebrochenen Pixeln; je Seite ein Pixel Rundung
    private const float TOLERANZ = 2;

    private BrowserSitzung _sitzung = null!;
    private TurnierbaumTurniere _turniere = null!;
    private TurnierbaumSeite _baum = null!;
    private SpielplanSeite _spielplan = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        await Seite.SetViewportSizeAsync(1920, 1080);
        _turniere = new TurnierbaumTurniere(Seite);
        _baum = new TurnierbaumSeite(Seite);
        _spielplan = new SpielplanSeite(Seite);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Rundenweise_Blaettern_UndSpielUmPlatzDreiZwischenHalbfinaleUndFinale()
    {
        await _turniere.MiniTurnierMitHalbfinaleAsync();

        await Expect(_baum.Koepfe).ToHaveTextAsync([HALBFINALE, PLATZ_DREI]);
        await Expect(_baum.Element("VorherigeRunde")).ToHaveCountAsync(0);
        var halbfinals = await TurnierbaumSeite.MittenAsync(_baum.LinkeKarten);
        var platzDrei = await TurnierbaumSeite.MittenAsync(_baum.RechteKarten);
        platzDrei.Should().ContainSingle().Which.Should().BeApproximately((halbfinals[0] + halbfinals[1]) / 2, TOLERANZ);

        await _baum.Element("NaechsteRunde").ClickAsync();
        await Expect(_baum.Koepfe).ToHaveTextAsync([PLATZ_DREI, FINALE]);
        await Expect(_baum.Element("NaechsteRunde")).ToHaveCountAsync(0);
        var links = await TurnierbaumSeite.MittenAsync(_baum.LinkeKarten);
        var finale = await TurnierbaumSeite.MittenAsync(_baum.RechteKarten);
        finale.Should().ContainSingle().Which.Should().BeApproximately(links.Single(), TOLERANZ);

        await _baum.Element("VorherigeRunde").ClickAsync();
        await Expect(_baum.Koepfe).ToHaveTextAsync([HALBFINALE, PLATZ_DREI]);
    }

    [Fact]
    public async Task Gesamtuebersicht_PasstEin_Zoomt_Verschiebt_UndBleibtNachEinemErgebnis()
    {
        await _turniere.MiniTurnierMitHalbfinaleAsync();
        await _baum.GesamtuebersichtAsync();

        await Expect(_spielplan.Liste).ToBeHiddenAsync();
        await Expect(_baum.Karten).ToHaveCountAsync(4);
        var eingepasst = await _baum.ZoomAsync();
        eingepasst.Should().BeInRange(20, 100);
        (await PasstAsync()).Should().BeTrue("eingepasst muss nichts gerollt werden");

        for (var i = 0; i < 4; i++) await _baum.Element("Vergroessern").ClickAsync();
        (await _baum.ZoomAsync()).Should().BeGreaterThan(eingepasst);
        await ZiehenAsync();
        await _baum.Element("Verkleinern").ClickAsync();
        var vorStrg = await _baum.ZoomAsync();
        await _baum.Gesamtbereich.HoverAsync();
        await Seite.Keyboard.DownAsync("Control");
        await Seite.Mouse.WheelAsync(0, -200);
        await Seite.Keyboard.UpAsync("Control");
        await Expect(_baum.Element("Zoom")).Not.ToHaveTextAsync($"{vorStrg} %");
        (await _baum.ZoomAsync()).Should().BeGreaterThan(vorStrg);

        // Ein Ergebnis baut den Baum neu: Zoom und Ausschnitt bleiben (K5)
        var zoom = await _baum.ZoomAsync();
        var ausschnitt = await AusschnittAsync();
        await _turniere.RundeSimulierenAsync();
        (await _baum.ZoomAsync()).Should().Be(zoom);
        (await AusschnittAsync()).Should().Be(ausschnitt);

        await _baum.Element("AllesAnzeigen").ClickAsync();
        await Expect(_baum.Element("Zoom")).ToHaveTextAsync($"{eingepasst} %");

        // Ein kleineres Fenster passt neu ein
        await Seite.SetViewportSizeAsync(800, 500);
        await Expect(_baum.Element("Zoom")).Not.ToHaveTextAsync($"{eingepasst} %");

        await _baum.Element("Rundenweise").ClickAsync();
        await Expect(_baum.Element("Gesamtuebersicht")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task Karten_ZeigenImSpielplan_PerKlickMenueUndTastatur_UndDerSiegerErscheint()
    {
        await _turniere.MiniTurnierMitHalbfinaleAsync();
        await _turniere.BisZumFinaleAsync();
        // Die Rundenwahl blättert den Baum nicht: zum Fenster mit dem Finale
        await _baum.Element("NaechsteRunde").ClickAsync();
        await Expect(_baum.Siegerfeld).ToContainTextAsync("Turniersieger noch offen");

        // Klick auf eine Karte der Übersicht: zurück zum Spielplan mit ihrer Runde
        await _baum.GesamtuebersichtAsync();
        await _baum.Karten.First.ClickAsync();
        await Expect(_spielplan.Kopfzeile).ToContainTextAsync($"SPIELE · {HALBFINALE}");

        // Der Baum steht noch beim Finale: zurück zu den Halbfinals. Rechtsklick wählt genau dieses Spiel
        await _baum.Element("VorherigeRunde").ClickAsync();
        await _baum.LinkeKarten.Nth(1).ClickAsync(new LocatorClickOptions { Button = MouseButton.Right });
        await _baum.Menueeintrag("Im Spielplan zeigen").ClickAsync();
        await Expect(_spielplan.Zeilen.Nth(1)).ToHaveAttributeAsync("aria-selected", "true");
        // Der Befehl setzt den Cursor ins Torfeld; erst danach den Fokus selbst bewegen
        await Expect(_spielplan.Feld("HeimTore")).ToBeFocusedAsync();

        // Tastatur: Umschalt+F10 an der Karte öffnet, Escape schließt und gibt den Fokus zurück
        await _baum.LinkeKarten.First.FocusAsync();
        await Seite.Keyboard.PressAsync("Shift+F10");
        await Expect(_baum.Menueeintrag("Im Spielplan zeigen")).ToBeFocusedAsync();
        await Seite.Keyboard.PressAsync("Escape");
        await Expect(_baum.Menue).ToHaveCountAsync(0);
        await Expect(_baum.LinkeKarten.First).ToBeFocusedAsync();

        // Die Zeichenfläche ist mit den Pfeiltasten rollbar
        await _baum.GesamtuebersichtAsync();
        for (var i = 0; i < 5; i++) await _baum.Element("Vergroessern").ClickAsync();
        var vorher = await AusschnittAsync();
        await _baum.Gesamtbereich.FocusAsync();
        await Seite.Keyboard.PressAsync("ArrowDown");
        await Seite.WaitForFunctionAsync(
            "y => document.querySelector(\"[data-testid='TurnierBaum.Gesamtbereich']\").scrollTop > y", vorher.Oben);
        await _baum.Element("Rundenweise").ClickAsync();

        // Ergebnis des Finales: Der Sieger erscheint ohne Neuladen
        await _spielplan.RundeWaehlenAsync(FINALE);
        await _baum.Element("NaechsteRunde").ClickAsync();
        await _turniere.RundeSimulierenAsync();
        await Expect(_baum.Turniersieger).ToBeVisibleAsync();
        await Expect(_baum.Siegerfeld).Not.ToContainTextAsync("noch offen");
    }

    private Task<bool> PasstAsync() => _baum.Gesamtbereich.EvaluateAsync<bool>(
        "e => e.scrollWidth <= e.clientWidth + 1 && e.scrollHeight <= e.clientHeight + 1");

    private async Task<(int Links, int Oben)> AusschnittAsync()
    {
        var werte = await _baum.Gesamtbereich.EvaluateAsync<int[]>("e => [Math.round(e.scrollLeft), Math.round(e.scrollTop)]");
        return (werte[0], werte[1]);
    }

    // Ziehen mit der Maus auf freier Fläche (nicht auf einer Karte)
    private async Task ZiehenAsync()
    {
        var vorher = await AusschnittAsync();
        var box = (await _baum.Gesamtbereich.BoundingBoxAsync())!;
        float x = box.X + 8, y = box.Y + 8;
        await Seite.Mouse.MoveAsync(x, y);
        await Seite.Mouse.DownAsync();
        await Seite.Mouse.MoveAsync(x - 80, y - 60, new MouseMoveOptions { Steps = 5 });
        await Seite.Mouse.UpAsync();
        // Beim Zoomen an der Mitte steht der Ausschnitt nicht am Rand: Ziehen nach links oben rollt weiter
        (await AusschnittAsync()).Should().NotBe(vorher);
    }
}
