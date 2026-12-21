using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Spielplan im Browser (#803, K1–K4 und K6): die Verdrahtung von Reiter, Runden, Spieltagen und
/// Mannschaftsauswahl an einer ausgelosten Gruppenphase. Die Zustände einzeln prüfen die bUnit-Tests.</summary>
public sealed class SpielplanTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string GRUPPENPHASE = TurniereSeite.GRUPPENPHASE;
    private const string KO_RUNDE = "K.o.-Runde";
    // Entscheidungsart, wie die Datenbank sie speichert (EntscheidungArt)
    private const int REGULAER = 0, SILVER_GOAL = 3, ELFMETER = 4, LOS = 7;
    private const string RANGLISTE = "UEFA-Klub-Koeffizient (Kassies)";

    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _turniere = null!;
    private AuslosungSeite _auslosung = null!;
    private SpielplanSeite _spielplan = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _turniere = new TurniereSeite(Seite);
        _auslosung = new AuslosungSeite(Seite);
        _spielplan = new SpielplanSeite(Seite);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Gruppenphase_VorUndNachDerAuslosung_Spieltage_Mannschaft()
    {
        var turnier = await _turniere.GruppenturnierAnlegenAsync();
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);

        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(GRUPPENPHASE);
        await Expect(_spielplan.Hinweis).ToHaveTextAsync("In dieser Runde gibt es noch keine Spiele.");

        await AuslosenAsync();
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(GRUPPENPHASE);
        await Expect(_spielplan.Zeilen).ToHaveCountAsync(4);
        await Expect(_spielplan.Gruppenkoepfe).ToHaveTextAsync(["Gruppe A", "Gruppe B"]);
        await Expect(_spielplan.Spalte("Kennung")).ToHaveTextAsync(["ST 1", "ST 1", "ST 1", "ST 1"]);
        await Expect(_spielplan.SpieltagZurueck).ToBeDisabledAsync();

        await _spielplan.SpieltagVor.ClickAsync();
        await Expect(_spielplan.Spalte("Kennung")).ToHaveTextAsync(["ST 2", "ST 2", "ST 2", "ST 2"]);
        await _spielplan.Spieltag.SelectOptionAsync(new SelectOptionValue { Label = "Alle Spieltage" });
        await Expect(_spielplan.Zeilen).ToHaveCountAsync(12);

        var mannschaft = await _spielplan.Spalte("Heim").First.InnerTextAsync();
        await _spielplan.Mannschaft.FillAsync(mannschaft);
        await _spielplan.Mannschaft.PressAsync("Enter");
        await Expect(_spielplan.Kopfzeile).ToContainTextAsync($"{mannschaft} · 3 Spiel(e)");
        await Expect(_spielplan.Zeilen).ToHaveCountAsync(3);
        await Expect(_spielplan.Spalte("Runde").First).ToContainTextAsync(GRUPPENPHASE);

        await _spielplan.Mannschaft.FillAsync("");
        await _spielplan.Mannschaft.PressAsync("Tab");
        await Expect(_spielplan.Kopfzeile).ToContainTextAsync($"SPIELE · {GRUPPENPHASE}");
    }

    [Fact]
    public async Task Rueckspiel_VerlaengerungUndElfmeter_NurMitDerTastatur()
    {
        var turnier = await KoTurnierAsync(rueckspiel: true);
        var heim = await _spielplan.Spalte("Heim").First.InnerTextAsync();
        var rueckspiel = _spielplan.Zeilen.Filter(new LocatorFilterOptions
            { Has = Seite.GetByTestId("Spiel.Auswaerts").GetByText(heim, new LocatorGetByTextOptions { Exact = true }) });

        // Eingabetaste führt ins erste Torfeld, Strg+S speichert
        await _spielplan.Zeilen.First.ClickAsync();
        await Seite.Keyboard.PressAsync("Enter");
        await Expect(_spielplan.Feld("HeimTore")).ToBeFocusedAsync();
        await Seite.Keyboard.TypeAsync("1");
        await Seite.Keyboard.PressAsync("Tab");
        await Seite.Keyboard.TypeAsync("0");
        await _spielplan.SpeichernAsync();
        await Expect(_spielplan.Spalte("Ergebnis").First).ToHaveTextAsync("1:0");

        // Pfeiltaste wählt um, Escape hebt die Auswahl auf und lässt den Fokus in der Liste
        await Expect(_spielplan.Liste).ToBeFocusedAsync();
        await Seite.Keyboard.PressAsync("ArrowDown");
        await Expect(_spielplan.Feld("HatErgebnis")).ToHaveCountAsync(0);
        await Seite.Keyboard.PressAsync("Escape");
        await Expect(_spielplan.Feld("Hinweis")).ToBeVisibleAsync();
        await Expect(_spielplan.Liste).ToBeFocusedAsync();

        await rueckspiel.ClickAsync();
        await _spielplan.StandAsync("Tore", 1, 0);
        // Ungespeichert: Neuladen und Schließen fragen nach
        await _auslosung.VerlassenGeschuetztAsync(true);
        // Anderes Spiel: Rückfrage; „Abbrechen“ lässt Auswahl und Eingabe stehen
        await _spielplan.Zeilen.First.ClickAsync();
        await Seite.GetByTestId("Dialog.Schliessen").ClickAsync();
        await Expect(_auslosung.Dialog).ToHaveCountAsync(0);
        await Expect(rueckspiel).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(_spielplan.Feld("HeimTore")).ToHaveValueAsync("1");
        await _spielplan.StandAsync("ToreVerlaengerung", 1, 0);
        await _spielplan.StandAsync("Elfmetertore", 4, 3);
        await _spielplan.SpeichernAsync();
        await _auslosung.VerlassenGeschuetztAsync(false);

        (await ErgebnisseAsync(turnier)).Should().Equal($"{REGULAER} 1:0 : ",
            $"{ELFMETER} 1:0 4:3 ");
    }

    [Fact]
    public async Task SilverGoal_Wiederholungsspiel_UndLos()
    {
        var turnier = await KoTurnierAsync(rueckspiel: false, "UEFA EM 2004 (Silver Goal)");
        await _spielplan.Zeilen.First.ClickAsync();
        await _spielplan.StandAsync("Tore", 1, 1);
        await _spielplan.StandAsync("ToreVerlaengerung", 2, 1);
        await _spielplan.Feld("SilverGoal").CheckAsync();
        await _spielplan.SpeichernAsync();

        await RegelwerkSetzenAsync(turnier, "Historisch: Wiederholungsspiel + Los");
        await SpielplanErneutOeffnenAsync(turnier);
        await _spielplan.Zeilen.Nth(1).ClickAsync();
        await _spielplan.StandAsync("Tore", 1, 1);
        await _spielplan.StandAsync("ToreWiederholung", 0, 0);
        await _spielplan.Feld("LosAuswaerts").CheckAsync();
        await _spielplan.SpeichernAsync();

        (await ErgebnisseAsync(turnier)).Should().Equal($"{SILVER_GOAL} 1:1 : ",
            $"{LOS} 1:1 : 0");
    }

    /// <summary>K.-o.-Runde mit vier Teams, ausgelost, im Spielplan geöffnet.</summary>
    private async Task<string> KoTurnierAsync(bool rueckspiel, string? regelwerk = null)
    {
        var turnier = await _turniere.TurnierMitEinerRundeAnlegenAsync(KO_RUNDE, 4, 2);
        if (rueckspiel)
        {
            await Seite.GetByTestId("Runden.MitRueckspiel").CheckAsync();
            await _turniere.SpeichernAsync();
        }
        if (regelwerk is not null) await RegelwerkSetzenAsync(turnier, regelwerk);
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);
        await AuslosenAsync(KO_RUNDE, 4);
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(KO_RUNDE);
        return turnier;
    }

    private async Task SpielplanErneutOeffnenAsync(string turnier)
    {
        await Seite.ReloadAsync();
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(KO_RUNDE);
    }

    private Task RegelwerkSetzenAsync(string turnier, string regelwerk) => server.Datenbank.AusfuehrenAsync(
        """
        UPDATE "TurnierInstanzen" SET "StandardRegelwerkId" = (SELECT "Id" FROM "Regelwerke" WHERE "Name" = @r)
        WHERE "Name" = @n
        """, ("r", regelwerk), ("n", turnier));

    /// <summary>Je Ergebnis: Entscheidungsart, Stand nach 90 Minuten, Elfmeterschießen, Heimtore des Wiederholungsspiels.</summary>
    private Task<IReadOnlyList<string>> ErgebnisseAsync(string turnier) => server.Datenbank.SpalteLesenAsync(
        """
        SELECT CONCAT(e."EntscheidungArt", ' ', e."HeimToreRegulaer", ':', e."AuswaertsToreRegulaer", ' ',
                      e."HeimElfmetertore", ':', e."AuswaertsElfmetertore", ' ', e."HeimToreWiederholung")
        FROM "SpielErgebnisse" e JOIN "Spiele" s ON s."Id" = e."SpielId"
        JOIN "TurnierRunden" r ON r."Id" = s."TurnierRundeId" JOIN "TurnierInstanzen" i ON i."Id" = r."TurnierInstanzId"
        WHERE i."Name" = @n ORDER BY s."Spielnummer"
        """, ("n", turnier));

    private async Task AuslosenAsync(string runde = GRUPPENPHASE, int? teams = null)
    {
        await Seite.GetByTestId("Turnierdurchfuehrung.Reiter.Auslosung").ClickAsync();
        // Erst wenn die Befehlsleiste zum Reiter passt, gehört „Neu“ zur Auslosung
        await Expect(_auslosung.Befehl("Toepfe")).ToBeVisibleAsync();
        await _auslosung.BereitAsync();
        await _auslosung.AnlegenAsync(runde, "Los 1", "Nach Töpfen");
        await _auslosung.RanglisteWaehlenAsync(RANGLISTE);
        await _auslosung.AutomatischBefuellenAsync();
        if (teams is { } anzahl) await Expect(_auslosung.Zuweisung).ToContainTextAsync($"Alle {anzahl} Teams zugewiesen");
        await _auslosung.DurchfuehrenAsync();
    }
}
