using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf den Reiter „Simulation“ der Seite Turnierdurchführung (#805). Nur Suchen und Bedienen.</summary>
public sealed class SimulationSeite(IPage seite)
{
    public ILocator Reiter => seite.GetByTestId("Turnierdurchfuehrung.Reiter.Simulation");

    public ILocator Karte => seite.GetByTestId("Spielbericht.Spiel");

    public ILocator Kopf(string name) => Karte.GetByTestId($"SpielKopf.{name}");

    public ILocator Vorschau => seite.GetByTestId("Simulation.Vorschau");

    /// <summary>Nach einem Sprung aus dem Spielplan: Der Reiter ist gewählt und hat den Fokus.</summary>
    public async Task SprungAngekommenAsync()
    {
        await Expect(Reiter).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(Reiter).ToBeFocusedAsync();
    }

    /// <summary>Die Art-Texte der Zeitleiste einer Seite („Heim“ oder „Auswaerts“).</summary>
    public Task<IReadOnlyList<string>> EreignisseAsync(string mannschaft) =>
        Karte.GetByTestId($"Spielbericht.{mannschaft}Ereignis").AllInnerTextsAsync();

    /// <summary>Die Arten der Marker des Zeitstrahls einer Seite.</summary>
    public Task<string[]> MarkerAsync(string mannschaft) =>
        Karte.GetByTestId($"Zeitstrahl.{mannschaft}Marker").EvaluateAllAsync<string[]>("m => m.map(x => x.dataset.art)");
}
