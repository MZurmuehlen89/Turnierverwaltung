using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Ausgeloste Liga mit 380 Spielen für die Messungen (#803, #805).</summary>
internal static class MessLiga
{
    public const string LIGA = "Liga";
    public const string ENDRUNDE = "Endrunde";
    private const string RANGLISTE = "UEFA-Klub-Koeffizient (Kassies)";

    public static async Task<string> AuslosenAsync(IPage seite)
    {
        var turniere = new TurniereSeite(seite);
        var runden = new RundenReiter(seite);
        var auslosung = new AuslosungSeite(seite);
        var name = RundenReiter.EindeutigerName();

        await turniere.OeffnenAsync();
        await runden.TurnierAnlegenAsync(name, 20);
        await runden.AnlegenAsync(LIGA, LIGA, 20, 2);
        await seite.GetByTestId("Runden.MitRueckspiel").CheckAsync();
        // Die zweite Runde bleibt leer: Von ihr aus wird das Öffnen der Liga gemessen
        await runden.AnlegenAsync(ENDRUNDE, LIGA, 2, 1);
        await runden.VorschlaegeUebernehmen.ClickAsync();
        await Expect(runden.VorschlaegeUebernehmen).ToBeDisabledAsync();
        await runden.SpeichernAsync();

        await auslosung.OeffnenAsync();
        await auslosung.TurnierWaehlenAsync(name);
        await auslosung.AnlegenAsync(LIGA, "Messung");
        await auslosung.RanglisteWaehlenAsync(RANGLISTE);
        await auslosung.AutomatischBefuellenAsync();
        await Expect(auslosung.Zuweisung).ToContainTextAsync("Alle 20 Teams zugewiesen");
        await auslosung.DurchfuehrenAsync();
        return name;
    }
}
