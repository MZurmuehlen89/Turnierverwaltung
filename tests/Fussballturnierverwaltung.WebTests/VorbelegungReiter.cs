using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf den Reiter „Vorbelegung“ der Seite Turniere (#800) für die Szenarien und die Messung. Nur Suchen
/// und Bedienen, keine Prüfungen. Die Kennungen sind die AutomationIds der WinUI (<c>Vorbelegung.*</c>).</summary>
public sealed class VorbelegungReiter(IPage seite)
{
    public ILocator Runden => seite.GetByTestId("Vorbelegung.Runden").GetByRole(AriaRole.Option);

    public ILocator Verfuegbar => seite.GetByTestId("Vorbelegung.Verfuegbar").GetByRole(AriaRole.Option);

    public ILocator Plaetze => seite.GetByTestId("Vorbelegung.Platz");

    public ILocator Entfernen => seite.GetByTestId("Vorbelegung.Entfernen");

    public ILocator Status => seite.GetByTestId("Vorbelegung.Status");

    public ILocator Abschliessen => seite.GetByTestId("Befehlsleiste.PaarungAbschliessen");

    public ILocator Zuruecksetzen => seite.GetByTestId("Befehlsleiste.VorbelegungZuruecksetzen");

    public ILocator Runde(string name) => Runden.Filter(new LocatorFilterOptions
    {
        Has = seite.GetByTestId("Vorbelegung.RundenName").GetByText(name, new LocatorGetByTextOptions { Exact = true }),
    });

    public async Task OeffnenAsync()
    {
        await seite.GetByTestId("Turniere.Reiter.Vorbelegung").ClickAsync();
        await Expect(seite.GetByTestId("Vorbelegung.Formular")).ToBeVisibleAsync();
        await Expect(seite.Locator(".platzhalter-zeile")).ToHaveCountAsync(0);
    }

    public async Task RundeWaehlenAsync(string name)
    {
        await Runde(name).ClickAsync();
        await Expect(Status).ToBeVisibleAsync();
    }
}
