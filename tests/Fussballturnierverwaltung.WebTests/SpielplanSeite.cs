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
