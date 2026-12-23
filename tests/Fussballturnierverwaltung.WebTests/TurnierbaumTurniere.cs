using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Turniere für die Szenarien und die Messung des Turnierbaums (#804): aus den Vorlagen des Seeds angelegt und
/// über die Oberfläche ausgelost.</summary>
public sealed class TurnierbaumTurniere(IPage seite)
{
    public const string GRUPPENPHASE = TurniereSeite.GRUPPENPHASE;
    public const string HALBFINALE = "Halbfinale";
    public const string PLATZ_DREI = "Spiel um Platz 3";
    public const string FINALE = "Finale";
    private const string RANGLISTE = "Ligapyramide Deutschland 2025/26";

    private readonly TurniereSeite _turniere = new(seite);
    private readonly AuslosungSeite _auslosung = new(seite);
    private readonly SpielplanSeite _spielplan = new(seite);

    /// <summary>Mini-Turnier (8 Teams) bis zum ausgelosten Halbfinale; öffnet den Spielplan beim Halbfinale. Liefert den Namen.</summary>
    public async Task<string> MiniTurnierMitHalbfinaleAsync()
    {
        var name = await AnlegenAsync("Mini-Turnier", "8 Teams");
        await AuslosenAsync(GRUPPENPHASE);
        await SimulierenAsync(GRUPPENPHASE);
        await AuslosenAsync(HALBFINALE);
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(HALBFINALE);
        return name;
    }

    /// <summary>Spielt das Mini-Turnier bis vor das Finale: Halbfinale, Spiel um Platz 3, Finale ausgelost.</summary>
    public async Task BisZumFinaleAsync()
    {
        await SimulierenAsync(HALBFINALE);
        await AuslosenAsync(PLATZ_DREI);
        await AuslosenAsync(FINALE);
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(FINALE);
    }

    public async Task<string> AnlegenAsync(string vorlage, string variante)
    {
        var name = TurniereSeite.EindeutigerName();
        await _turniere.OeffnenAsync();
        await _turniere.AusVorlageAnlegenAsync(name, vorlage, variante);
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(name);
        return name;
    }

    public async Task AuslosenAsync(string runde)
    {
        await seite.GetByTestId("Turnierdurchfuehrung.Reiter.Auslosung").ClickAsync();
        // Erst wenn die Befehlsleiste zum Reiter passt, gehört „Neu“ zur Auslosung
        await Expect(_auslosung.Befehl("Toepfe")).ToBeVisibleAsync();
        await _auslosung.BereitAsync();
        await _auslosung.AnlegenAsync(runde, $"Los {runde}");
        await _auslosung.RanglisteWaehlenAsync(RANGLISTE);
        await _auslosung.AutomatischBefuellenAsync();
        await _auslosung.DurchfuehrenAsync();
    }

    private async Task SimulierenAsync(string runde)
    {
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(runde);
        await RundeSimulierenAsync();
    }

    /// <summary>Simuliert die gewählte Runde über die Befehlsleiste und wartet auf das Ende.</summary>
    public async Task RundeSimulierenAsync()
    {
        await seite.GetByTestId("Befehlsleiste.Simulieren").ClickAsync();
        await seite.GetByTestId("Befehlsleiste.SimulierenRunde").ClickAsync();
        await Expect(_spielplan.Spalte("Status").First).ToHaveTextAsync("Fertig");
        await _spielplan.BereitAsync();
    }
}
