using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf die Seite „Einzelspiel-Simulation“ (#805). Nur Suchen und Bedienen.</summary>
public sealed class EinzelspielSeite(IPage seite)
{
    public ILocator Element(string name) => seite.GetByTestId($"Einzelspiel.{name}");

    public ILocator Befehl(string name) => seite.GetByTestId($"Befehlsleiste.{name}");

    /// <summary>Die Karte eines Spiels, mit ihrer vollen Kennung („Spielbericht.Spiel“, „Einzelspiel.Hinspiel“).</summary>
    public ILocator Kopf(string karte, string name) => seite.GetByTestId(karte).GetByTestId($"SpielKopf.{name}");

    public ILocator Karte(string kennung) => seite.GetByTestId(kennung);

    public async Task OeffnenAsync()
    {
        await seite.GetByTestId("Navigation.EinzelspielSimulation").ClickAsync();
        await Expect(Element("Heim")).ToBeVisibleAsync();
        await Expect(seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
    }

    public async Task WaehlenAsync(string heim, string auswaerts)
    {
        await SuchenAsync("Heim", heim);
        await SuchenAsync("Auswaerts", auswaerts);
    }

    public async Task HinspielAsync(int heim, int auswaerts)
    {
        await Element("HinspielHeimTore").FillAsync(heim.ToString());
        await Element("HinspielAuswaertsTore").FillAsync(auswaerts.ToString());
        await Element("HinspielUebernehmen").ClickAsync();
        await Expect(Kopf("Einzelspiel.Gesamt", "Score")).ToHaveTextAsync($"{heim}:{auswaerts}");
        await Expect(Element("RueckspielAusstehend")).ToBeVisibleAsync();
    }

    private async Task SuchenAsync(string feld, string mannschaft)
    {
        await Element(feld).FillAsync(mannschaft);
        await Element(feld).PressAsync("Enter");
        await Expect(Element(feld)).ToHaveValueAsync(mannschaft);
    }
}
