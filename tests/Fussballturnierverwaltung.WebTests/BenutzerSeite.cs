using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf die Seite „Helfer-Zugänge“ (#658) und die Anmeldung mit PIN. Nur Suchen und Bedienen.</summary>
public sealed class HelferZugaengeSeite(IPage seite)
{
    /// <summary>Legt im Turnier einen Zugang an, lässt den Code zeigen und liefert die PIN.</summary>
    public async Task<string> AnlegenAsync(string turnier, string bezeichnung)
    {
        await seite.GetByTestId("Navigation.HelferZugaenge").ClickAsync();
        await Expect(seite.GetByTestId("HelferZugaenge.Formular")).ToBeVisibleAsync();
        var auswahl = seite.GetByTestId("HelferZugaenge.Turnier");
        var wert = await auswahl.Locator("option").Filter(new LocatorFilterOptions { HasText = turnier })
            .GetAttributeAsync("value");
        await auswahl.SelectOptionAsync(wert!);

        await seite.GetByTestId("Befehlsleiste.Neu").ClickAsync();
        await seite.GetByTestId("HelferZugaenge.Bezeichnung").FillAsync(bezeichnung);
        await seite.GetByTestId("Befehlsleiste.Speichern").ClickAsync();
        await Expect(seite.GetByTestId("HelferZugaenge.ListeName").Filter(
            new LocatorFilterOptions { HasTextString = bezeichnung })).ToBeVisibleAsync();

        await seite.GetByTestId("HelferZugaenge.CodeZeigen").ClickAsync();
        await Expect(seite.GetByTestId("HelferZugaenge.QrCode")).ToBeVisibleAsync();
        return await seite.GetByTestId("HelferZugaenge.Pin").TextContentAsync() ?? "";
    }

    /// <summary>Sperrt den gewählten Zugang und bestätigt die Rückfrage.</summary>
    public async Task SperrenAsync()
    {
        await seite.GetByTestId("Befehlsleiste.ZugangSperren").ClickAsync();
        await seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(seite.GetByTestId("Befehlsleiste.ZugangSperren")).ToContainTextAsync("Entsperren");
    }

    public static async Task AnmeldenAsync(IPage seite, string pin)
    {
        await seite.GetByLabel("PIN").FillAsync(pin);
        await seite.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
    }
}
