using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf die Seite Mannschaften (#797) für <see cref="MannschaftenTests"/> und die Messung. Nur Suchen und
/// Bedienen, keine Prüfungen. Die Kennungen sind die AutomationIds der WinUI (<c>Mannschaften.*</c>).</summary>
public sealed class MannschaftenSeite(IPage seite)
{
    public ILocator Neu => seite.GetByTestId("Befehlsleiste.Neu");

    public ILocator Speichern => seite.GetByTestId("Befehlsleiste.Speichern");
    /// <inheritdoc cref="Befehlsleiste.SpeichernAsync"/>
    public Task SpeichernAsync() => Befehlsleiste.SpeichernAsync(seite);

    public ILocator Abbrechen => seite.GetByTestId("Befehlsleiste.Abbrechen");

    public ILocator Loeschen => seite.GetByTestId("Befehlsleiste.Loeschen");

    public ILocator Menueeintrag => seite.GetByTestId("Navigation.Mannschaften");

    public ILocator Formular => seite.GetByTestId("Mannschaften.Formular");

    public ILocator Liste => seite.GetByTestId("Mannschaften.Liste");

    public ILocator Feld(string name) => seite.GetByTestId($"Mannschaften.{name}");

    /// <summary>Der Listeneintrag mit genau diesem Namen (das Listenelement, damit ein Klick auswählt).</summary>
    public ILocator Zeile(string name) =>
        Liste.GetByRole(AriaRole.Option).Filter(new LocatorFilterOptions { Has = seite.GetByTestId("Mannschaften.ListeName").GetByText(name, new LocatorGetByTextOptions { Exact = true }) });

    public async Task OeffnenAsync()
    {
        await Menueeintrag.ClickAsync();
        await Expect(Formular).ToBeVisibleAsync();
        await Expect(seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
    }

    /// <summary>„Neu“, Name, Kurzname und Offensiv-Rating eingeben, speichern; wartet, bis die Mannschaft in der Liste steht.</summary>
    public async Task AnlegenAsync(string name, string kurzname, int offensiv)
    {
        await Neu.ClickAsync();
        await Feld("Name").FillAsync(name);
        await Feld("Kurzname").FillAsync(kurzname);
        await Feld("Offensiv").FillAsync(offensiv.ToString());
        await Speichern.ClickAsync();
        await Expect(Zeile(name)).ToBeVisibleAsync();
    }

    /// <summary>Wählt in einer Knopfgruppe den Knopf (<c>Mannschaften.Kondition.Schwach</c>).</summary>
    public ILocator Knopf(string gruppe, string wert) => Feld($"{gruppe}.{wert}");

    public static string EindeutigerName() => $"WebTest {Guid.NewGuid().ToString("N")[..8]}";
}
