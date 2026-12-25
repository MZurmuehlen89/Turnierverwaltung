using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf die Seite Regelwerke (Pilotseite, #794) für die Szenarien in #796. Nur Suchen und Bedienen, keine
/// Prüfungen: Die Tests sagen selbst, was sie erwarten.</summary>
public sealed class RegelwerkeSeite(IPage seite)
{
    public ILocator Name => seite.GetByLabel("Name", new PageGetByLabelOptions { Exact = true });

    /// <summary>Der Kopf, solange etwas ungespeichert ist; sonst trifft der Locator nichts.</summary>
    public ILocator UngespeichertAnzeige => seite.Locator("[data-testid='Hauptfenster.Befehlsleiste'][data-status='Ungespeichert']");

    public ILocator Formular => seite.GetByTestId("Regelwerke.Formular");

    public ILocator Neu => seite.GetByTestId("Befehlsleiste.Neu");

    public ILocator Speichern => seite.GetByTestId("Befehlsleiste.Speichern");

    public ILocator Loeschen => seite.GetByTestId("Befehlsleiste.Loeschen");

    public ILocator Anzahl => seite.GetByTestId("Regelwerke.Anzahl");

    public ILocator Menueeintrag => seite.GetByTestId("Navigation.Regelwerke");

    /// <summary>Der Listeneintrag mit genau diesem Namen.</summary>
    public ILocator Eintrag(string name) =>
        seite.GetByTestId("Regelwerke.ListeName").Filter(new LocatorFilterOptions { HasTextString = name });

    public async Task OeffnenAsync()
    {
        await Menueeintrag.ClickAsync();
        await Expect(Formular).ToBeVisibleAsync();
        await Expect(seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
    }

    /// <summary>Wartet, bis die Liste geladen ist, und liefert die Zahl der Regelwerke aus der Anzeige „n Regelwerke“.</summary>
    public async Task<int> AnzahlLesenAsync()
    {
        await Expect(Anzahl).ToHaveTextAsync(new System.Text.RegularExpressions.Regex(@"^\d+"));
        var text = await Anzahl.InnerTextAsync();
        return int.Parse(new string(text.TakeWhile(char.IsDigit).ToArray()));
    }

    /// <summary>„Neu“ und ein Name: Das Formular zeigt dann ungespeicherte Änderungen.</summary>
    public async Task NeuMitNamenAsync(string name)
    {
        await Neu.ClickAsync();
        await Name.FillAsync(name);
        await Expect(UngespeichertAnzeige).ToBeVisibleAsync();
    }

    public static string EindeutigerName() => $"WebTest {Guid.NewGuid().ToString("N")[..8]}";
}
