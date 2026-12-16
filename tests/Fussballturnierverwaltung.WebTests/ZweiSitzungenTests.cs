using FluentAssertions;
using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Zwei Browser-Kontexte am selben Server sind getrennte Sitzungen (#796, K2 = #611 K2): Was A öffnet, umschaltet
/// oder fragt, sieht B nicht, und das Schließen von A stört B nicht. Würde ein Sitzungsdienst (<c>MainViewModel</c>,
/// <c>ThemeService</c>) versehentlich Singleton, zeigte B den Zustand von A.</summary>
public sealed class ZweiSitzungenTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private BrowserSitzung _a = null!;
    private BrowserSitzung _b = null!;

    public async ValueTask InitializeAsync()
    {
        _a = await BrowserSitzung.OeffnenAsync(server, browser, "a");
        _b = await BrowserSitzung.OeffnenAsync(server, browser, "b");
    }

    public async ValueTask DisposeAsync()
    {
        await _a.DisposeAsync();
        await _b.DisposeAsync();
    }

    [Fact]
    public async Task ZustandVonA_ErreichtBNicht_UndSchliessenVonAStoertBNicht()
    {
        var seiteA = new RegelwerkeSeite(_a.Seite);
        var seiteB = new RegelwerkeSeite(_b.Seite);

        // A: Regelwerke öffnen, auf Dunkel schalten, eine Rückfrage öffnen (Menüwechsel mit ungespeicherter Eingabe)
        await seiteA.OeffnenAsync();
        await _a.Seite.GetByTestId("Hauptfenster.Modus").ClickAsync();
        await Expect(_a.Seite.GetByTestId("Hauptfenster")).ToHaveClassAsync(new Regex("dunkel"));
        await seiteA.NeuMitNamenAsync(RegelwerkeSeite.EindeutigerName());
        await seiteA.Menueeintrag.ClickAsync();
        await Expect(_a.Seite.GetByTestId("Dialog")).ToBeVisibleAsync();

        // B: weiter Startseite, Hell, keine Rückfrage, keine ungespeicherte Änderung
        await Expect(_b.Seite.GetByText("Bitte im Menü eine Seite wählen.")).ToBeVisibleAsync();
        await Expect(_b.Seite.GetByTestId("Hauptfenster")).Not.ToHaveClassAsync(new Regex("dunkel"));
        await Expect(_b.Seite.GetByTestId("Dialog")).ToHaveCountAsync(0);
        await Expect(seiteB.UngespeichertAnzeige).ToHaveCountAsync(0);

        // Zwei verschiedene Sitzungen (der Rahmen zeigt „Sitzung <Kennung>“)
        var sitzungA = await _a.Seite.Locator(".menue-sitzung").InnerTextAsync();
        var sitzungB = await _b.Seite.Locator(".menue-sitzung").InnerTextAsync();
        sitzungA.Should().MatchRegex(@"^Sitzung [0-9a-f]+$");
        sitzungB.Should().MatchRegex(@"^Sitzung [0-9a-f]+$").And.NotBe(sitzungA);

        // A wird geschlossen (Tab weg, Circuit am Server beendet): B lässt sich weiter bedienen
        await _a.Seite.CloseAsync();
        await seiteB.OeffnenAsync();
        await Expect(_b.Seite.GetByTestId("Hauptfenster.Fehler")).ToHaveCountAsync(0);
        await Expect(seiteB.Formular).ToBeVisibleAsync();
    }
}
