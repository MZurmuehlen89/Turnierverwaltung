using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Die Befehlsleiste, die alle Seiten teilen.</summary>
internal static class Befehlsleiste
{
    /// <summary>Klickt „Speichern“ und wartet, bis „Ungespeicherte Änderungen“ verschwunden ist; erst dann steht die
    /// Änderung in der Datenbank. Weder „Speichern gesperrt“ (auch während des Speicherns) noch der neue Wert in der
    /// Liste reicht: Sie zeigt das geänderte Objekt schon, während noch geschrieben wird.</summary>
    public static async Task SpeichernAsync(IPage seite)
    {
        await seite.GetByTestId("Befehlsleiste.Speichern").ClickAsync();
        await Expect(seite.GetByTestId("Hauptfenster.Ungespeichert")).ToHaveCountAsync(0);
    }
}
