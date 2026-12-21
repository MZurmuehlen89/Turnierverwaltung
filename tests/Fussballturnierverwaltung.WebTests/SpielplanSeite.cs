using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf den Reiter „Spielplan“ der Seite Turnierdurchführung (#803). Nur Suchen und Bedienen; die
/// Kennungen sind die AutomationIds der WinUI.</summary>
public sealed class SpielplanSeite(IPage seite)
{
    public ILocator Reiter => seite.GetByTestId("Turnierdurchfuehrung.Reiter.Spielplan");

    public ILocator Runde(string name) => seite.GetByTestId("Spielplan.Runden")
        .GetByRole(AriaRole.Option, new LocatorGetByRoleOptions { Name = name, Exact = true });

    public ILocator Kopfzeile => seite.GetByTestId("Spielplan.Kopfzeile");

    public ILocator Hinweis => seite.GetByTestId("Spielplan.Hinweis");

    public ILocator Liste => seite.GetByTestId("Spielplan.Spiele");

    public ILocator Zeilen => Liste.GetByRole(AriaRole.Row);

    public ILocator Gruppenkoepfe => Liste.Locator(".trennband");

    public ILocator Spalte(string name) => Liste.GetByTestId($"Spiel.{name}");

    public ILocator Mannschaft => seite.GetByTestId("Spielplan.Mannschaft");

    public ILocator Spieltag => seite.GetByTestId("Spielplan.Spieltag");

    public ILocator SpieltagZurueck => seite.GetByTestId("Spielplan.SpieltagZurueck");

    public ILocator SpieltagVor => seite.GetByTestId("Spielplan.SpieltagVor");

    public ILocator Feld(string name) => seite.GetByTestId($"Ergebnis.{name}");

    /// <summary>Tippt Heim- und Auswärtstore in eine Zeile der Ergebnisleiste (<c>Tore</c>, <c>Elfmetertore</c> …).</summary>
    public async Task StandAsync(string art, int heim, int auswaerts)
    {
        await Feld($"Heim{art}").FillAsync(heim.ToString());
        await Feld($"Auswaerts{art}").FillAsync(auswaerts.ToString());
    }

    /// <summary>Strg+S und warten, bis die Leiste das gespeicherte Ergebnis zeigt.</summary>
    public async Task SpeichernAsync()
    {
        await seite.Keyboard.PressAsync("Control+s");
        await Expect(Feld("HatErgebnis")).ToBeVisibleAsync();
    }

    public async Task OeffnenAsync()
    {
        await Reiter.ClickAsync();
        await Expect(Reiter).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(seite.GetByTestId("Spielplan.Runden")).ToBeVisibleAsync();
    }

    public async Task RundeWaehlenAsync(string name)
    {
        await Runde(name).ClickAsync();
        await Expect(Kopfzeile).ToContainTextAsync($"SPIELE · {name}");
    }
}
