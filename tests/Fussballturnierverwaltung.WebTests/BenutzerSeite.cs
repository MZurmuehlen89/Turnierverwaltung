using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf die Seite „Benutzer“ (#847) und die Anmeldung mit PIN. Nur Suchen und Bedienen.</summary>
public sealed class BenutzerSeite(IPage seite)
{
    /// <summary>Legt einen Benutzer an, ordnet ihn dem Turnier zu, lässt den Code zeigen und liefert die PIN.</summary>
    public async Task<string> AnlegenAsync(string turnier, string name, string rolle = "Zuschauer")
    {
        await seite.GetByTestId("Navigation.Benutzer").ClickAsync();
        await Expect(seite.GetByTestId("Benutzer.Formular")).ToBeVisibleAsync();

        await seite.GetByTestId("Befehlsleiste.Neu").ClickAsync();
        await seite.GetByTestId("Benutzer.Name").FillAsync(name);
        await seite.GetByTestId("Befehlsleiste.Speichern").ClickAsync();
        await Expect(seite.GetByTestId("Benutzer.ListeName").Filter(
            new LocatorFilterOptions { HasTextString = name })).ToBeVisibleAsync();

        await ZuordnenAsync(turnier, rolle);

        await seite.GetByTestId("Benutzer.CodeZeigen").ClickAsync();
        await Expect(seite.GetByTestId("Benutzer.QrCode")).ToBeVisibleAsync();
        return await seite.GetByTestId("Benutzer.Pin").TextContentAsync() ?? "";
    }

    /// <summary>Ordnet dem gewählten Benutzer ein Turnier zu und speichert.</summary>
    public async Task ZuordnenAsync(string turnier, string rolle)
    {
        await seite.GetByLabel(turnier).CheckAsync();
        await TurniereSeite.WaehlenAsync(seite.GetByTestId("Zuordnung.NeueRolle"), rolle);
        await seite.GetByTestId("Zuordnung.Hinzufuegen").ClickAsync();
        await Expect(seite.GetByTestId("Zuordnung.Name").Filter(
            new LocatorFilterOptions { HasTextString = turnier })).ToBeVisibleAsync();
        await SpeichernAsync();
    }

    public async Task SpeichernAsync()
    {
        var speichern = seite.GetByTestId("Befehlsleiste.Speichern");
        await speichern.ClickAsync();
        await Expect(speichern).ToBeDisabledAsync();
    }

    /// <summary>Deaktiviert den gewählten Benutzer und bestätigt die Rückfrage.</summary>
    public async Task DeaktivierenAsync(string name)
    {
        await seite.GetByTestId("Befehlsleiste.BenutzerDeaktivieren").ClickAsync();
        await seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(seite.GetByTestId("Benutzer.ListeName").Filter(
            new LocatorFilterOptions { HasTextString = name })).ToHaveCountAsync(0);
    }

    public static async Task AnmeldenAsync(IPage seite, string pin)
    {
        await seite.GetByLabel("PIN").FillAsync(pin);
        await seite.GetByRole(AriaRole.Button, new() { Name = "Anmelden" }).ClickAsync();
    }
}
