using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Reiter „Runden“ im Browser (#816, K2, K4, K6, K8): die Abläufe der FlaUI-Klasse <c>RundenVonHandTests</c>.
/// Jeder Test legt sein eigenes Turnier an. Zustände und Verdrahtung je Feld prüfen die bUnit-Tests, die Regeln
/// <c>RundenViewModelTests</c>.</summary>
public sealed class RundenTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string GRUPPENPHASE = "Gruppenphase";
    private const string HALBFINALE = "Halbfinale";
    private const string FINALE = "Finale";
    private const int TEAMS = 8;

    private BrowserSitzung _sitzung = null!;
    private RundenReiter _runden = null!;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        await new TurniereSeite(_sitzung.Seite).OeffnenAsync();
        _runden = new RundenReiter(_sitzung.Seite);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Runden_AnlegenUmbenennenEntfernenUndSpeichern()
    {
        var name = RundenReiter.EindeutigerName();
        await _runden.TurnierAnlegenAsync(name, TEAMS);
        await _runden.AnlegenAsync(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        await _runden.AnlegenAsync("Zwischenrunde", "Liga", 4, 2);
        await _runden.AnlegenAsync(FINALE, "Finale", 2, 1);

        await _runden.AuswaehlenAsync(GRUPPENPHASE);
        await _runden.Feld("Ausgang").FillAsync(TEAMS.ToString());
        await _runden.Meldungen.ClickAsync();
        await Expect(_runden.Meldung("müssen kleiner als Eingangsteams")).ToBeVisibleAsync();
        await _runden.Feld("Ausgang").FillAsync("4");
        await Expect(_runden.Meldung("müssen kleiner als Eingangsteams")).ToHaveCountAsync(0);

        await _runden.AuswaehlenAsync("Zwischenrunde");
        await _runden.AusfuellenAsync(HALBFINALE, "K.o.-Runde", 4, 2);
        await _runden.AnlegenAsync("Überzählig", "Liga", 2, 1);
        await _sitzung.Seite.GetByTestId("Befehlsleiste.Loeschen").ClickAsync();
        await Expect(_runden.Namen).ToHaveTextAsync([GRUPPENPHASE, HALBFINALE, FINALE]);
        await Expect(_runden.Meldungen).ToHaveCountAsync(0);
        await _runden.SpeichernAsync();

        await _runden.ErneutOeffnenAsync(name);
        await Expect(_runden.Namen).ToHaveTextAsync([GRUPPENPHASE, HALBFINALE, FINALE]);
    }

    [Fact]
    public async Task Rundenfehler_MarkiertFeldUndListe_DieLeisteWaehltDieRunde()
    {
        const string UNGERADE = "Runde 'Halbfinale': K.-o.-Rundenarten benötigen eine gerade Eingangsmannschaftsanzahl (war: 5).";
        const string KETTE = "Runde 2 ('Halbfinale') erwartet 5 Mannschaften, Runde 1 ('Gruppenphase') liefert aber 4.";
        await _runden.TurnierAnlegenAsync(RundenReiter.EindeutigerName(), TEAMS);
        await _runden.AnlegenAsync(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        await _runden.AnlegenAsync(HALBFINALE, "K.o.-Runde", 4, 2);
        await _runden.AnlegenAsync(FINALE, "Finale", 2, 1);

        await _runden.AuswaehlenAsync(HALBFINALE);
        await _runden.Feld("Eingang").FillAsync("5");
        await Expect(_runden.Feld("Eingang")).ToHaveAccessibleDescriptionAsync(UNGERADE);
        await Expect(_runden.FehlerAnzahl(HALBFINALE)).ToHaveTextAsync("2");

        await _runden.AuswaehlenAsync(FINALE);
        await _runden.Meldungen.ClickAsync();
        await _runden.Meldung(UNGERADE).ClickAsync();
        await Expect(_runden.Feld("Name")).ToHaveValueAsync(HALBFINALE);
        await Expect(_runden.Feld("Eingang")).ToBeFocusedAsync();

        await _runden.AuswaehlenAsync(FINALE);
        await _runden.Meldungen.ClickAsync();
        await _runden.Meldung(KETTE).ClickAsync();
        await Expect(_runden.Feld("Name")).ToHaveValueAsync(HALBFINALE);
    }

    [Fact]
    public async Task Regelfehler_DieLeisteOeffnetDieRegelUndSpringtInDieZeile()
    {
        const string ZU_GROSS = "Platzierung 5 übersteigt die Gruppengröße (4) der Quellrunde 'Gruppenphase'.";
        await _runden.TurnierAnlegenAsync(RundenReiter.EindeutigerName(), TEAMS);
        await _runden.AnlegenAsync(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        await _runden.AnlegenAsync(HALBFINALE, "K.o.-Runde", 4, 2);

        await _runden.AuswaehlenAsync(GRUPPENPHASE);
        await _runden.AusgehendeRegelAnlegenAsync(HALBFINALE);
        var platzBis = _runden.Feld("RegelPlatzBis").First;
        await platzBis.FillAsync("5");
        await Expect(platzBis).ToHaveAccessibleDescriptionAsync(ZU_GROSS);
        await Expect(_runden.FehlerAnzahl(GRUPPENPHASE)).ToHaveTextAsync("2");

        await _runden.Feld("RegelSchliessen").ClickAsync();
        await _runden.AuswaehlenAsync(HALBFINALE);
        await _runden.Meldungen.ClickAsync();
        await _runden.Meldung(ZU_GROSS).ClickAsync();

        await Expect(_runden.Feld("Name")).ToHaveValueAsync(GRUPPENPHASE);
        await Expect(_runden.Feld("RegelPlatzBis").First).ToBeFocusedAsync();
    }

    [Fact]
    public async Task TopfLiga_BereichUndEinGegnerJeTopf_BleibenNachDemSpeichernErhalten()
    {
        const string LIGAPHASE = "Ligaphase";
        const string BEZEICHNUNG = "Champions League";
        var name = RundenReiter.EindeutigerName();
        await _runden.TurnierAnlegenAsync(name, 36);
        await _runden.AnlegenAsync(LIGAPHASE, "Topf-Liga (Swiss-Modell)", 36, 24);
        await _runden.KlappbereichOeffnenAsync("AuslosungBereich");
        await Expect(_runden.Feld("EinGegnerJeTopf")).Not.ToBeCheckedAsync();
        await _runden.Feld("EinGegnerJeTopf").CheckAsync();
        await _runden.KlappbereichOeffnenAsync("BereicheBereich");
        await _runden.Feld("BereichNeu").ClickAsync();
        await _runden.Feld("BereichBezeichnung").FillAsync(BEZEICHNUNG);
        await _runden.Feld("BereichBis").FillAsync("8");
        await Expect(_runden.Meldungen).ToHaveCountAsync(0);
        await _runden.SpeichernAsync();

        await _runden.ErneutOeffnenAsync(name);
        await _runden.AuswaehlenAsync(LIGAPHASE);
        await Expect(_runden.Feld("BereichVon")).ToHaveValueAsync("1");
        await Expect(_runden.Feld("BereichBis")).ToHaveValueAsync("8");
        await Expect(_runden.Feld("BereichBezeichnung")).ToHaveValueAsync(BEZEICHNUNG);
        await Expect(_runden.Feld("EinGegnerJeTopf")).ToBeCheckedAsync();
    }

    [Fact]
    public async Task Uebergangsregel_PlatzVonUndBis_BleibenNachDemSpeichernErhalten()
    {
        const string GERING = "gering – es wird offen gespielt";
        var name = RundenReiter.EindeutigerName();
        await _runden.TurnierAnlegenAsync(name, TEAMS);
        await _runden.AnlegenAsync(GRUPPENPHASE, "Gruppenphase", TEAMS, 4, gruppen: 2);
        await _runden.AnlegenAsync(HALBFINALE, "K.o.-Runde", 4, 2);
        await TurniereSeite.WaehlenAsync(_runden.Feld("Spielbedeutung"), GERING);
        await Expect(TurniereSeite.Gewaehlt(_runden.Feld("Spielbedeutung"))).ToHaveTextAsync(GERING);

        await _runden.AuswaehlenAsync(GRUPPENPHASE);
        await _runden.AusgehendeRegelAnlegenAsync(HALBFINALE);
        var von = _runden.Feld("RegelPlatzVon");
        var bis = _runden.Feld("RegelPlatzBis");
        await Expect(bis).ToHaveCountAsync(2);
        // Je Gruppe die Plätze 2–3 statt 1–2
        for (var zeile = 0; zeile < 2; zeile++)
        {
            await bis.Nth(zeile).FillAsync("3");
            await von.Nth(zeile).FillAsync("2");
        }
        await Expect(_runden.Meldungen).ToHaveCountAsync(0);
        await _runden.SpeichernAsync();

        await _runden.ErneutOeffnenAsync(name);
        await _runden.AuswaehlenAsync(GRUPPENPHASE);
        await _runden.Feld("RegelAuswaehlen").ClickAsync();
        for (var zeile = 0; zeile < 2; zeile++)
        {
            await Expect(von.Nth(zeile)).ToHaveValueAsync("2");
            await Expect(bis.Nth(zeile)).ToHaveValueAsync("3");
        }
        await _runden.AuswaehlenAsync(HALBFINALE);
        await Expect(TurniereSeite.Gewaehlt(_runden.Feld("Spielbedeutung"))).ToHaveTextAsync(GERING);
    }
}
