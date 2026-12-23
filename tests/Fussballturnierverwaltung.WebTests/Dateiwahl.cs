using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Eine Datei in die Dateieingabe des Auswahldialogs legen (#797, #807).</summary>
internal static class Dateiwahl
{
    /// <summary>Wartet zuerst, bis Blazor den Handler der Eingabe angemeldet hat (das geschieht erst nach dem Zeichnen):
    /// Eine vorher gesetzte Datei ginge verloren, der Dialog bliebe offen.</summary>
    public static async Task SetzenAsync(IPage seite, string kennung, FilePayload datei)
    {
        var eingabe = seite.GetByTestId($"{kennung}.Datei");
        await Expect(eingabe).ToHaveJSPropertyAsync("_blazorInputFileNextFileId", 0);
        await eingabe.SetInputFilesAsync(datei);
        await Expect(seite.GetByTestId(kennung)).ToHaveCountAsync(0);
    }
}
