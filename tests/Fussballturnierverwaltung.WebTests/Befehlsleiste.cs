using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Die Befehlsleiste, die alle Seiten teilen.</summary>
internal static class Befehlsleiste
{
    /// <summary>Klickt „Speichern“ und wartet, bis nichts mehr ungespeichert ist; erst dann steht die
    /// Änderung in der Datenbank. Weder „Speichern gesperrt“ (auch während des Speicherns) noch der neue Wert in der
    /// Liste reicht: Sie zeigt das geänderte Objekt schon, während noch geschrieben wird.</summary>
    public static async Task SpeichernAsync(IPage seite)
    {
        await seite.GetByTestId("Befehlsleiste.Speichern").ClickAsync();
        await Expect(seite.Locator("[data-testid='Hauptfenster.Befehlsleiste'][data-status='Ungespeichert']")).ToHaveCountAsync(0);
    }
}
