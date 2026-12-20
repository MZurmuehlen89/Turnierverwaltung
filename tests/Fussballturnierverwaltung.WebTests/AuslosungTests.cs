using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Auslosung im Browser (#801, K1, K3–K6, K9): die Verdrahtung über Seite, Befehlsleiste, Ziehen mit echter Maus
/// und Datenbank, die Abläufe aus <c>AuslosungsNebenwegeTests</c>, <c>TeilnehmerpoolTests</c>, <c>KlubWmTests</c> und
/// <c>TopfLigaTests</c>. Die Regeln selbst prüfen die Unit- und ViewModel-Tests.</summary>
public sealed class AuslosungTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string GRUPPENPHASE = "Gruppenphase";
    private const string RANGLISTE = "UEFA-Klub-Koeffizient (Kassies)";

    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _turniere = null!;
    private AuslosungSeite _auslosung = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "a");
        _turniere = new TurniereSeite(Seite);
        _auslosung = new AuslosungSeite(Seite);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Gruppenphase_TurnierWaehlen_ToepfeFuellen_LosenZuruecksetzenNeuLosen()
    {
        await _auslosung.OeffnenAsync();
        await Expect(Seite.GetByTestId("Auslosung.Hinweis")).ToHaveTextAsync("Kein Turnier gewählt");
        var turnier = await GruppenturnierAnlegenAsync();
        // Neue Sitzung: erst so ist sicher kein Turnier gewählt
        await Seite.ReloadAsync();
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);
        await _auslosung.AnlegenAsync(GRUPPENPHASE, "Los 1", "Nach Töpfen");

        // Doppelklick, markieren und Zielknopf, Ziehen, „×“
        var erster = await AuslosungSeite.Name(_auslosung.Verfuegbar.First).InnerTextAsync();
        await _auslosung.Verfuegbar.First.DblClickAsync();
        await Expect(AuslosungSeite.Name(_auslosung.Topf(1))).ToHaveTextAsync([erster]);
        await _auslosung.Verfuegbar.First.ClickAsync();
        await Seite.GetByTestId("Auslosung.ZuTopf").Filter(new LocatorFilterOptions { HasText = "Topf 2" }).ClickAsync();
        await Expect(_auslosung.Topf(2)).ToHaveCountAsync(1);
        await _auslosung.Verfuegbar.First.DragToAsync(Seite.GetByTestId("Auslosung.Topf2"));
        await Expect(_auslosung.Topf(2)).ToHaveCountAsync(2);
        await _auslosung.Topf(1).First.DragToAsync(Seite.GetByTestId("Auslosung.Topf2"));
        await Expect(_auslosung.Topf(2)).ToHaveCountAsync(3);
        await _auslosung.Topf(2).First.GetByRole(AriaRole.Button).ClickAsync();
        await Expect(_auslosung.Topf(2)).ToHaveCountAsync(2);

        await _auslosung.Befehl("Toepfe").ClickAsync();
        await Seite.GetByRole(AriaRole.Menuitem, new PageGetByRoleOptions { Name = "Alle leeren" }).ClickAsync();
        await BestaetigenAsync();
        await Expect(_auslosung.Topf(2)).ToHaveCountAsync(0);
        await _auslosung.RanglisteWaehlenAsync(RANGLISTE);
        await _auslosung.AutomatischBefuellenAsync();
        // Die Automatik legt so viele Töpfe an, wie eine Gruppe Plätze hat
        for (var topf = 1; topf <= 4; topf++) await Expect(_auslosung.Topf(topf)).ToHaveCountAsync(2);

        // Auslosungs-Regel über die Befehlsleiste, dann losen, zurücksetzen, neu losen
        await ImRegelMenueAsync(async regel =>
        {
            await regel.CheckAsync();
            await Expect(regel).ToBeCheckedAsync();
            // Wieder aus: acht Spitzenvereine aus wenigen Ländern wären damit nicht auslosbar
            await regel.UncheckAsync();
            await Expect(regel).Not.ToBeCheckedAsync();
        });
        await _auslosung.DurchfuehrenAsync();
        // Abgeschlossen: die Regeln sind gesperrt (#626)
        await ImRegelMenueAsync(regel => Expect(regel).ToBeDisabledAsync());
        await Expect(_auslosung.Gruppen).ToHaveTextAsync(["Gruppe A", "Gruppe B"]);
        await Expect(_auslosung.ErgebnisTeams).ToHaveCountAsync(8);
        (await SpieleAsync(turnier)).Should().Be(12);

        // Ohne Ergebnisse fragt das Zurücksetzen nicht nach
        await _auslosung.Befehl("AuslosungZuruecksetzen").ClickAsync();
        await Expect(_auslosung.Kopfzeile).ToContainTextAsync("Status: Vorbereitung");
        await _auslosung.DurchfuehrenAsync();
        (await SpieleAsync(turnier)).Should().Be(12, "neu losen legt keine Spiele doppelt an");

        // Löschen fragt nach
        await _auslosung.Befehl("Loeschen").ClickAsync();
        await BestaetigenAsync();
        await Expect(Seite.GetByTestId("Auslosung.Liste").GetByRole(AriaRole.Option)).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Teilnehmerpool_KlubWm_TauschSperrtDieAutomatik_FragtBeimVerlassen_UndLost()
    {
        var turnier = await VorlageAnlegenAsync("FIFA Klub-WM", "32 Teams · ab 2025");
        await _auslosung.OeffnenAsync();
        await Expect(_auslosung.Turniername).ToHaveTextAsync(turnier);
        await _auslosung.AnlegenAsync(GRUPPENPHASE, "Klub-WM Gruppen");

        await _auslosung.ReiterAsync("ReiterTeilnehmerpool");
        await Expect(_auslosung.Pool).ToHaveCountAsync(32);
        await Expect(_auslosung.Quote("Gesamt")).ToContainTextAsync("32 / 32");

        var heraus = await AuslosungSeite.Name(_auslosung.Pool.First).InnerTextAsync();
        await _auslosung.Pool.First.DblClickAsync();
        await Expect(_auslosung.Quote("Gesamt")).ToContainTextAsync("31 / 32");
        await Expect(Seite.GetByTestId("Teilnehmerpool.Maengel")).Not.ToBeEmptyAsync();
        await _auslosung.Befehl("Toepfe").ClickAsync();
        await Expect(_auslosung.Befehl("ToepfeAutomatischBefuellen")).ToBeDisabledAsync();
        await Seite.Keyboard.PressAsync("Escape");

        // Verlustschutz: Menüwechsel fragt, „Nein“ lässt den Pool stehen
        await Seite.GetByTestId("Navigation.Mannschaften").ClickAsync();
        await Seite.GetByTestId("Dialog.Schliessen").ClickAsync();
        await Expect(_auslosung.Pool).ToHaveCountAsync(31);
        await Seite.WaitForFunctionAsync(
            "() => { const e = new Event('beforeunload', { cancelable: true }); window.dispatchEvent(e); return e.defaultPrevented; }");

        // Dasselbe Team zurück: ein anderes könnte aus einem anderen Verband kommen
        // Die lange Liste baut nur die sichtbaren Zeilen: erst suchen, dann markieren
        await Seite.GetByTestId("Teilnehmerpool.Filter").FillAsync(heraus);
        await _auslosung.Weitere.Filter(new LocatorFilterOptions { HasText = heraus }).First.ClickAsync();
        await Seite.GetByTestId("Teilnehmerpool.Aufnehmen").ClickAsync();
        await Seite.GetByTestId("Teilnehmerpool.Filter").FillAsync("");
        await Expect(_auslosung.Pool).ToHaveCountAsync(32);

        await _auslosung.ReiterAsync("ReiterLostoepfe");
        await _auslosung.RanglisteWaehlenAsync(RANGLISTE);
        await _auslosung.AutomatischBefuellenAsync();
        await Expect(_auslosung.Zuweisung).ToContainTextAsync("Alle 32 Teams zugewiesen");
        await _auslosung.DurchfuehrenAsync();
        await Expect(_auslosung.ErgebnisTeams).ToHaveCountAsync(32);
    }

    [Fact]
    public async Task Ligaphase_ConferenceLeague_ZeigtGegnerMatrixMitTeamFokus()
    {
        await VorlageAnlegenAsync(TurniereSeite.VORLAGE, TurniereSeite.VARIANTE);
        await _auslosung.OeffnenAsync();
        await _auslosung.AnlegenAsync("Ligaphase", "Los Ligaphase");
        await Expect(_auslosung.Zuweisung).ToContainTextAsync("Alle 36 Teams zugewiesen");

        await _auslosung.DurchfuehrenAsync();

        await Expect(Seite.GetByTestId("Ziehung.Matrix")).ToHaveCountAsync(6);
        var team = Seite.GetByTestId("Ziehung.MatrixTeam").First;
        await team.ClickAsync();
        var fokus = Seite.GetByTestId("Auslosung.FokusGegner");
        await Expect(fokus).ToContainTextAsync($"Gegner von {await team.InnerTextAsync()}");
        await Expect(Seite.Locator(".matrix-zelle.hervorgehoben")).ToHaveCountAsync(6);
        await Seite.GetByTestId("Auslosung.FokusAufheben").ClickAsync();
        await Expect(fokus).ToHaveCountAsync(0);
    }

    private async Task<string> GruppenturnierAnlegenAsync()
    {
        await _turniere.OeffnenAsync();
        var runden = new RundenReiter(Seite);
        var name = RundenReiter.EindeutigerName();
        await runden.TurnierAnlegenAsync(name, 8);
        await runden.AnlegenAsync(GRUPPENPHASE, "Gruppenphase", 8, 4, gruppen: 2);
        await _turniere.SpeichernAsync();
        return name;
    }

    private async Task<string> VorlageAnlegenAsync(string vorlage, string variante)
    {
        await _turniere.OeffnenAsync();
        var name = TurniereSeite.EindeutigerName();
        await _turniere.AusVorlageAnlegenAsync(name, vorlage, variante);
        return name;
    }

    private async Task ImRegelMenueAsync(Func<ILocator, Task> aktion)
    {
        await _auslosung.Befehl("AuslosungsRegeln").ClickAsync();
        var regel = Seite.GetByRole(AriaRole.Checkbox, new PageGetByRoleOptions { Name = "Kein gleiches Land" });
        await aktion(regel);
        // Das Menü bleibt beim Umschalten offen; ein Klick daneben schließt es
        await Seite.Mouse.ClickAsync(5, 700);
        await Expect(regel).ToHaveCountAsync(0);
    }

    private async Task BestaetigenAsync()
    {
        await Seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(_auslosung.Dialog).ToHaveCountAsync(0);
    }

    private Task<long> SpieleAsync(string turnier) => server.Datenbank.WertLesenAsync<long>(
        """
        SELECT COUNT(*) FROM "Spiele" s
        JOIN "TurnierRunden" r ON r."Id" = s."TurnierRundeId"
        JOIN "TurnierInstanzen" i ON i."Id" = r."TurnierInstanzId"
        WHERE i."Name" = @turnier
        """, ("turnier", turnier));
}
