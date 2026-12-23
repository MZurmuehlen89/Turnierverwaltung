using System.Text.RegularExpressions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Ausgeloste Liga mit 380 Spielen für die Messungen (#803, #805).</summary>
internal static class MessLiga
{
    public const string LIGA = "Liga";
    public const string ENDRUNDE = "Endrunde";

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
        await auslosung.RundeAuslosenAsync(LIGA, 20);
        return name;
    }

    /// <summary>Simuliert die ganze Runde der ausgelosten Liga und lässt den Spielplan offen.</summary>
    public static async Task SpielenAsync(IPage seite, SpielplanSeite spielplan)
    {
        await spielplan.OeffnenAsync();
        await spielplan.RundeWaehlenAsync(LIGA);
        await seite.GetByTestId("Befehlsleiste.Simulieren").ClickAsync();
        await seite.GetByTestId("Befehlsleiste.SimulierenRunde").ClickAsync();
        await Expect(spielplan.Ergebnisse.Last).ToContainTextAsync(new Regex(@"\d"), new LocatorAssertionsToContainTextOptions { Timeout = 60_000 });
        await spielplan.BereitAsync();
    }
}
