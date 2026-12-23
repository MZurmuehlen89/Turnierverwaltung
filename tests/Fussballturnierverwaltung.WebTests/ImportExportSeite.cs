using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Griffe auf die Seite „Import / Export“ (#807). Die Kennungen sind die AutomationIds der WinUI
/// (<c>ImportExport.*</c>).</summary>
public sealed class ImportExportSeite(IPage seite)
{
    public ILocator Status => seite.GetByTestId("ImportExport.Status");

    public ILocator Fehlermeldung => seite.GetByTestId("ImportExport.Fehlermeldung");

    public ILocator ImportDetail => seite.GetByTestId("ImportExport.ImportDetail");

    public ILocator Feld(string name) => seite.GetByTestId($"ImportExport.{name}");

    public async Task OeffnenAsync()
    {
        await seite.GetByTestId("Navigation.ImportExport").ClickAsync();
        await Expect(Feld("MannschaftenImportieren")).ToBeVisibleAsync();
        await Expect(seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
    }

    public async Task TurnierWaehlenAsync(string name) =>
        await Feld("Turnier").SelectOptionAsync(new SelectOptionValue { Label = name });

    /// <summary>Klickt den Export-Knopf und liefert Dateinamen und Inhalt des Downloads.</summary>
    public async Task<(string Name, byte[] Inhalt)> HerunterladenAsync(string knopf)
    {
        var download = await seite.RunAndWaitForDownloadAsync(() => Feld(knopf).ClickAsync());
        return (download.SuggestedFilename, await File.ReadAllBytesAsync(await download.PathAsync()));
    }

    public async Task HochladenAsync(string inhalt)
    {
        await Feld("MannschaftenImportieren").ClickAsync();
        // Blazor meldet den Handler der Dateieingabe erst nach dem Zeichnen an: Eine vorher gesetzte Datei ginge verloren
        await Expect(seite.GetByTestId("CsvAuswahl.Datei")).ToHaveJSPropertyAsync("_blazorInputFileNextFileId", 0);
        await seite.GetByTestId("CsvAuswahl.Datei").SetInputFilesAsync(
            new FilePayload { Name = "mannschaften.csv", MimeType = "text/csv", Buffer = System.Text.Encoding.UTF8.GetBytes(inhalt) });
        await Expect(seite.GetByTestId("CsvAuswahl")).ToHaveCountAsync(0);
    }
}
