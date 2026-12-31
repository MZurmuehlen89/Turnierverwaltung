using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Spielplan im Browser (#803, K1–K7): die Verdrahtung von Reiter, Runden, Spieltagen, Ergebnisleiste und
/// Tabellen. Die Zustände einzeln prüfen die bUnit-Tests.</summary>
public sealed class SpielplanTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string GRUPPENPHASE = TurniereSeite.GRUPPENPHASE;
    private const string KO_RUNDE = "K.o.-Runde";
    private const string SCHWEIZER = "Schweizer System";
    private const string VORRUNDE = "Vorrunde";
    private const string ENDRUNDE = "Endrunde";
    // Entscheidungsart, wie die Datenbank sie speichert (EntscheidungArt)
    private const int REGULAER = 0, SILVER_GOAL = 3, ELFMETER = 4, LOS = 7;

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
        // Anderer Reiter: dieselbe Rückfrage; „Abbrechen“ bleibt beim Spielplan
        await Seite.GetByRole(AriaRole.Tab, new PageGetByRoleOptions { Name = "Auslosung" }).ClickAsync();
        await Seite.GetByTestId("Dialog.Schliessen").ClickAsync();
        await Expect(_auslosung.Dialog).ToHaveCountAsync(0);
        await Expect(Seite.GetByRole(AriaRole.Tab, new PageGetByRoleOptions { Name = "Spielplan" }))
            .ToHaveAttributeAsync("aria-selected", "true");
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

    [Fact]
    public async Task Punktevortrag_StehtNachDerVorrundeInDerTabelleDerEndrunde()
    {
        var turnier = await VorUndEndrundeAnlegenAsync();
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);
        await AuslosenAsync(VORRUNDE, 4, art: null);
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(ENDRUNDE);
        await Expect(_spielplan.Tabellenzeilen).ToHaveCountAsync(0);

        await _spielplan.RundeWaehlenAsync(VORRUNDE);
        await _spielplan.Spieltag.SelectOptionAsync(new SelectOptionValue { Label = "Alle Spieltage" });
        await Expect(_spielplan.Zeilen).ToHaveCountAsync(6);
        for (var spiel = 0; spiel < 6; spiel++) await _spielplan.ErgebnisAsync(spiel, 1, 0);
        var punkte = new Dictionary<string, int>();
        foreach (var zeile in await _spielplan.Tabellenzeilen.AllAsync())
            punkte[await zeile.GetByTestId("Tabelle.Mannschaft").InnerTextAsync()] =
                int.Parse(await zeile.GetByTestId("Tabelle.Punkte").InnerTextAsync());
        punkte.Values.Sum().Should().Be(18);

        await _spielplan.RundeWaehlenAsync(ENDRUNDE);
        await Expect(_spielplan.Tabellenzeilen).ToHaveCountAsync(2);
        foreach (var zeile in await _spielplan.Tabellenzeilen.AllAsync())
        {
            var quelle = punkte[await zeile.GetByTestId("Tabelle.Mannschaft").InnerTextAsync()];
            await Expect(zeile.GetByTestId("Tabelle.Vortrag")).ToHaveTextAsync($"{(quelle + 1) / 2}{(quelle % 2 == 1 ? "↑" : "")}");
        }
    }

    [Fact]
    public async Task PlatzhalterVorschau_ZeigtDenTabellenersten_OhneEingabefelder()
    {
        var turnier = await VorUndEndrundeAnlegenAsync();
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);
        await AuslosenAsync(VORRUNDE, 4, art: null);
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(VORRUNDE);
        var sieger = await _spielplan.Spalte("Heim").First.InnerTextAsync();
        await _spielplan.ErgebnisAsync(0, 5, 0);

        // Ein Spiel mit Platzhaltern hat keine Eingabefelder
        await _spielplan.RundeWaehlenAsync(ENDRUNDE);
        var platzhalter = await _spielplan.Spalte("Heim").InnerTextAsync();
        await _spielplan.Zeilen.First.ClickAsync();
        await Expect(_spielplan.Feld("Platzhalter")).ToBeVisibleAsync();
        await Expect(_spielplan.Feld("HeimTore")).ToHaveCountAsync(0);

        var vorschau = Seite.GetByTestId("Befehlsleiste.PlatzhalterVorschau");
        await vorschau.ClickAsync();
        await Expect(_spielplan.Spalte("Heim")).ToContainTextAsync(sieger);
        await vorschau.ClickAsync();
        await Expect(_spielplan.Spalte("Heim")).ToHaveTextAsync(platzhalter);
    }

    [Fact]
    public async Task SchweizerSystem_NaechsterSpieltagErstWennAllesGespielt()
    {
        // Die 3 Spieltage schlägt das Formular bei 8 Teams selbst vor
        var turnier = await _turniere.TurnierMitEinerRundeAnlegenAsync(SCHWEIZER, 8, 1);
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);
        await AuslosenAsync(SCHWEIZER, 8, art: null);
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(SCHWEIZER);

        for (var spieltag = 1; spieltag <= 3; spieltag++)
        {
            await Expect(_spielplan.SchweizerFortschritt).ToHaveTextAsync($"Spieltag {spieltag} von 3");
            // Die Spieltag-Auswahl gibt es erst ab dem zweiten Spieltag
            if (spieltag > 1) await _spielplan.Spieltag.SelectOptionAsync(new SelectOptionValue { Label = "Alle Spieltage" });
            await Expect(_spielplan.Zeilen).ToHaveCountAsync(4 * spieltag);
            for (var spiel = 0; spiel < 4; spiel++)
            {
                await Expect(_spielplan.NaechsterSpieltag).ToBeDisabledAsync();
                await _spielplan.ErgebnisAsync(4 * (spieltag - 1) + spiel, 1, 0);
            }
            if (spieltag < 3) await _spielplan.NaechsterSpieltag.ClickAsync();
        }
        await Expect(_spielplan.NaechsterSpieltag).ToBeDisabledAsync();
    }

    [Fact]
    public async Task Kontextmenue_EingebenSimulierenLoeschenMitRueckfrageZurFolgerunde()
    {
        var turnier = await VorUndEndrundeAnlegenAsync();
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);
        await AuslosenAsync(VORRUNDE, 4, art: null);
        await _spielplan.OeffnenAsync();
        await _spielplan.RundeWaehlenAsync(VORRUNDE);
        await _spielplan.Spieltag.SelectOptionAsync(new SelectOptionValue { Label = "Alle Spieltage" });
        await Expect(_spielplan.Zeilen).ToHaveCountAsync(6);

        // Rechtsklick: „Ergebnis eingeben“ setzt den Cursor ins Torfeld
        await _spielplan.Zeilen.First.ClickAsync(new LocatorClickOptions { Button = MouseButton.Right });
        await Expect(_spielplan.Menue.GetByRole(AriaRole.Menuitem)).ToHaveCountAsync(9);
        await Expect(_spielplan.Menueeintrag("Ergebnis löschen (noch kein Ergebnis)")).ToBeDisabledAsync();
        await _spielplan.Menueeintrag("Ergebnis eingeben").ClickAsync();
        await Expect(_spielplan.Feld("HeimTore")).ToBeFocusedAsync();
        await _spielplan.StandAsync("Tore", 1, 0);
        await _spielplan.SpeichernAsync();

        // Rest der Vorrunde über die Befehlsleiste, das Endspiel über „⋮“
        await Seite.GetByTestId("Befehlsleiste.Simulieren").ClickAsync();
        await Seite.GetByTestId("Befehlsleiste.SimulierenRunde").ClickAsync();
        await Expect(_spielplan.Spalte("Status")).ToHaveTextAsync(Enumerable.Repeat("Fertig", 6).ToArray());
        await _spielplan.RundeWaehlenAsync(ENDRUNDE);
        await _spielplan.ZeilenMenue(0).ClickAsync();
        await _spielplan.Menue.GetByRole(AriaRole.Menuitem, new LocatorGetByRoleOptions { Name = "Simulieren", Exact = true }).ClickAsync();
        await Expect(_spielplan.Spalte("Status")).ToHaveTextAsync("Fertig");

        // Menütaste: Löschen nennt die Folgerunde; abgelehnt bleibt alles
        await _spielplan.RundeWaehlenAsync(VORRUNDE);
        await _spielplan.Spieltag.SelectOptionAsync(new SelectOptionValue { Label = "Alle Spieltage" });
        await _spielplan.Zeilen.First.ClickAsync();
        await _spielplan.Liste.PressAsync("Shift+F10");
        await Expect(_spielplan.Menueeintrag("Ergebnis ändern")).ToBeFocusedAsync();
        for (var i = 0; i < 4; i++) await Seite.Keyboard.PressAsync("ArrowDown");
        await Expect(_spielplan.Menueeintrag("Ergebnis löschen")).ToBeFocusedAsync();
        await Seite.Keyboard.PressAsync("Enter");
        await Expect(_auslosung.Dialog).ToContainTextAsync("in Folgerunden");
        await Seite.GetByTestId("Dialog.Schliessen").ClickAsync();
        await Expect(_spielplan.Spalte("Status").First).ToHaveTextAsync("Fertig");

        await _spielplan.ZeilenMenue(0).ClickAsync();
        await _spielplan.Menueeintrag("Ergebnis löschen").ClickAsync();
        await Seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(_spielplan.Ergebnisse.First).ToHaveTextAsync("-:-");
        await _spielplan.RundeWaehlenAsync(ENDRUNDE);
        await Expect(_spielplan.Ergebnisse).ToHaveTextAsync("-:-");

        // Mannschaft in der Tabelle: in die Statistik und zurück, der Fokus folgt jeweils auf den Zielreiter (#806 K6)
        await _spielplan.RundeWaehlenAsync(VORRUNDE);
        var name = _spielplan.Tabellenzeilen.First.GetByTestId("Tabelle.Mannschaft");
        var mannschaft = await name.InnerTextAsync();
        await name.ClickAsync(new LocatorClickOptions { Button = MouseButton.Right });
        await Seite.GetByTestId("Tabelle.Menue")
            .GetByRole(AriaRole.Menuitem, new LocatorGetByRoleOptions { Name = "Statistik anzeigen" }).ClickAsync();
        await Expect(Seite.GetByTestId("Turnierdurchfuehrung.Reiter.Statistik")).ToBeFocusedAsync();
        await Expect(Seite.GetByTestId("Statistik.Kopf")).ToContainTextAsync(mannschaft);
        await Seite.GetByTestId("Statistik.AlleSpiele").ClickAsync();
        await Expect(_spielplan.Reiter).ToBeFocusedAsync();
        await Expect(_spielplan.Kopfzeile).ToContainTextAsync($"{mannschaft} · ");
    }

    /// <summary>K9 und K10: Zwei Browser speichern gleichzeitig Ergebnisse derselben Runde. Wer die Runde neu lädt, sieht
    /// fremde Ergebnisse, gelöschte Ergebnisse und die daraus aufgelösten Mannschaften der Folgerunde.</summary>
    [Fact]
    public async Task ZweiSitzungen_SpeichernGleichzeitig_NeuladenZeigtFremdeAenderungen()
    {
        var turnier = await VorUndEndrundeAnlegenAsync();
        await _auslosung.OeffnenAsync();
        await _auslosung.TurnierWaehlenAsync(turnier);
        await AuslosenAsync(VORRUNDE, 4, art: null);
        await _spielplan.OeffnenAsync();
        // A hat die Folgerunde einmal geladen: Ihre Platzhalter liegen nun im Speicher der Sitzung
        await _spielplan.RundeWaehlenAsync(ENDRUNDE);
        var platzhalter = await _spielplan.Spalte("Heim").InnerTextAsync();
        await AlleSpieltageAsync(_spielplan, VORRUNDE);

        await using var zweite = await BrowserSitzung.OeffnenAsync(server, browser, "b");
        var auslosungB = new AuslosungSeite(zweite.Seite);
        var spielplanB = new SpielplanSeite(zweite.Seite);
        await auslosungB.OeffnenAsync();
        await auslosungB.TurnierWaehlenAsync(turnier);
        await spielplanB.OeffnenAsync();
        await AlleSpieltageAsync(spielplanB, VORRUNDE);

        // Drei Paare, jedes Mal drücken beide im selben Moment Strg+S
        for (var zeile = 0; zeile < 6; zeile += 2)
        {
            await EingebenAsync(_spielplan, zeile, 2, 1);
            await EingebenAsync(spielplanB, zeile + 1, 0, 3);
            await Task.WhenAll(_spielplan.SpeichernAsync(), spielplanB.SpeichernAsync());
        }
        foreach (var seite in new[] { Seite, zweite.Seite })
        {
            await Expect(seite.GetByTestId("Hauptfenster.Fehler")).ToHaveCountAsync(0);
            await Expect(seite.GetByTestId("Dialog")).ToHaveCountAsync(0);
        }
        (await ErgebnisseAsync(turnier)).Should().HaveCount(6);

        // A zeigt nach dem Neuladen die aufgelöste Folgerunde, alle Ergebnisse und die Tabelle mit allen Spielen
        await _spielplan.RundeWaehlenAsync(ENDRUNDE);
        await Expect(_spielplan.Spalte("Heim")).Not.ToHaveTextAsync(platzhalter);
        await AlleSpieltageAsync(_spielplan, VORRUNDE);
        await Expect(_spielplan.Ergebnisse).ToHaveTextAsync(["2:1", "0:3", "2:1", "0:3", "2:1", "0:3"]);
        await Expect(_spielplan.Spalte("Status")).ToHaveTextAsync(Enumerable.Repeat("Fertig", 6).ToArray());
        await _spielplan.Zeilen.First.ClickAsync();
        await Expect(_spielplan.Tabellenzeilen).ToHaveCountAsync(4);
        await Expect(_spielplan.Tabellenzeilen.Locator("td:nth-child(3)")).ToHaveTextAsync(["3", "3", "3", "3"]);

        // B löscht ein Ergebnis: Nach dem Neuladen fehlt es auch bei A, die Folgerunde hat wieder Platzhalter
        await spielplanB.ZeilenMenue(0).ClickAsync();
        await spielplanB.Menueeintrag("Ergebnis löschen").ClickAsync();
        await zweite.Seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(spielplanB.Ergebnisse.First).ToHaveTextAsync("-:-");
        await _spielplan.RundeWaehlenAsync(ENDRUNDE);
        await Expect(_spielplan.Spalte("Heim")).ToHaveTextAsync(platzhalter);
        await AlleSpieltageAsync(_spielplan, VORRUNDE);
        await Expect(_spielplan.Ergebnisse.First).ToHaveTextAsync("-:-");
        await Expect(_spielplan.Spalte("Status").First).ToHaveTextAsync("Geplant");
    }

    /// <summary>#656 K15: Zwei Sitzungen bearbeiten dasselbe Ergebnis, danach dieselbe Runde. Wer zuletzt speichert, bekommt
    /// die Meldung und entscheidet mit der Tastatur; der Fokus fällt dabei nicht ins Leere.</summary>
    [Fact]
    public async Task ZweiSitzungen_DasselbeSpielUndDieselbeRunde_MeldenDenKonflikt()
    {
        var turnier = await KoTurnierAsync(rueckspiel: false);
        await using var zweite = await BrowserSitzung.OeffnenAsync(server, browser, "b");
        var auslosungB = new AuslosungSeite(zweite.Seite);
        var spielplanB = new SpielplanSeite(zweite.Seite);
        await auslosungB.OeffnenAsync();
        await auslosungB.TurnierWaehlenAsync(turnier);
        await spielplanB.OeffnenAsync();
        await spielplanB.RundeWaehlenAsync(KO_RUNDE);

        // B trägt 2:1 ein, A hat dasselbe Spiel offen
        await EingebenAsync(_spielplan, 0, 3, 0);
        await spielplanB.ErgebnisAsync(0, 2, 1);
        await Seite.Keyboard.PressAsync("Control+s");
        var meldung = Seite.GetByRole(AriaRole.Alert).Filter(new LocatorFilterOptions { HasText = "Deine Eingabe ist nicht gespeichert." });
        await Expect(meldung).ToContainTextAsync("2:1");
        await Expect(_spielplan.Feld("HeimTore")).ToHaveValueAsync("3");
        await _spielplan.Feld("KonfliktTrotzdem").PressAsync("Enter");
        await Expect(_spielplan.Ergebnisse.First).ToHaveTextAsync("3:0");
        await Expect(_spielplan.Liste).ToBeFocusedAsync();

        // Jetzt ist B veraltet und übernimmt den Stand von A
        await spielplanB.StandAsync("Tore", 4, 0);
        await zweite.Seite.Keyboard.PressAsync("Control+s");
        await spielplanB.Feld("KonfliktNeuLaden").PressAsync("Enter");
        await Expect(spielplanB.Ergebnisse.First).ToHaveTextAsync("3:0");
        await Expect(spielplanB.Feld("KonfliktText")).ToHaveCountAsync(0);

        // Die Runde: B speichert zuerst, A bekommt die Meldung und lädt neu
        var (rundenA, rundenB) = (new RundenReiter(Seite), new RundenReiter(zweite.Seite));
        await RundeOeffnenAsync(Seite, turnier);
        await RundeOeffnenAsync(zweite.Seite, turnier);
        await rundenB.Feld("Name").FillAsync("Runde von B");
        await rundenB.SpeichernAsync();
        await rundenA.Feld("Name").FillAsync("Runde von A");
        await Seite.GetByTestId("Befehlsleiste.Speichern").ClickAsync();
        await Expect(rundenA.Feld("KonfliktText")).ToContainTextAsync("Deine Änderungen sind nicht gespeichert.");
        await rundenA.Feld("KonfliktNeuLaden").PressAsync("Enter");
        await Expect(Seite.GetByTestId("Runden.Konflikt")).ToHaveCountAsync(0);
        await Expect(Seite.Locator("[role='tab'][aria-selected='true']").First).ToBeFocusedAsync();
        await rundenA.AuswaehlenAsync("Runde von B");
        (await ErgebnisseAsync(turnier)).Should().Equal($"{REGULAER} 3:0 : ");
    }

    private static async Task RundeOeffnenAsync(IPage seite, string turnier)
    {
        var (turniere, runden) = (new TurniereSeite(seite), new RundenReiter(seite));
        await turniere.OeffnenAsync();
        await turniere.AuswaehlenAsync(turnier);
        await runden.OeffnenAsync();
        await runden.AuswaehlenAsync(KO_RUNDE);
    }

    private static async Task AlleSpieltageAsync(SpielplanSeite spielplan, string runde)
    {
        await spielplan.RundeWaehlenAsync(runde);
        await spielplan.Spieltag.SelectOptionAsync(new SelectOptionValue { Label = "Alle Spieltage" });
        await Expect(spielplan.Zeilen).ToHaveCountAsync(6);
    }

    private static async Task EingebenAsync(SpielplanSeite spielplan, int zeile, int heim, int auswaerts)
    {
        await spielplan.Zeilen.Nth(zeile).ClickAsync();
        await Expect(spielplan.Zeilen.Nth(zeile)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(spielplan.Feld("HatErgebnis")).ToHaveCountAsync(0);
        await spielplan.StandAsync("Tore", heim, auswaerts);
    }

    /// <summary>Liga mit vier Teams, deren erste zwei in eine Liga-Endrunde mit halbiertem Punktevortrag einziehen;
    /// die Endrunde ist vorbelegt. Liefert den Namen des Turniers.</summary>
    private async Task<string> VorUndEndrundeAnlegenAsync()
    {
        var runden = new RundenReiter(Seite);
        var vorbelegung = new VorbelegungReiter(Seite);
        var name = RundenReiter.EindeutigerName();
        await _turniere.OeffnenAsync();
        await runden.TurnierAnlegenAsync(name, 4);
        await runden.AnlegenAsync(VORRUNDE, "Liga", 4, 2);
        await runden.AnlegenAsync(ENDRUNDE, "Liga", 2, 1);
        await runden.VorschlaegeUebernehmen.ClickAsync();
        await Expect(runden.VorschlaegeUebernehmen).ToBeDisabledAsync();
        await runden.AuswaehlenAsync(ENDRUNDE);
        await TurniereSeite.WaehlenAsync(runden.Feld("Punkteuebernahme"), "halbiert, aufgerundet (Belgien)");
        await runden.KlappbereichOeffnenAsync("AuslosungBereich");
        await runden.Feld("PaarungFestVorgegeben").CheckAsync();
        await runden.SpeichernAsync();

        await vorbelegung.OeffnenAsync();
        await vorbelegung.RundeWaehlenAsync(ENDRUNDE);
        await Expect(vorbelegung.Verfuegbar).ToHaveCountAsync(2);
        await vorbelegung.Verfuegbar.First.DblClickAsync();
        await Expect(vorbelegung.Verfuegbar).ToHaveCountAsync(1);
        await vorbelegung.Verfuegbar.First.DblClickAsync();
        await vorbelegung.Abschliessen.ClickAsync();
        await Expect(vorbelegung.Runde(ENDRUNDE)).ToContainTextAsync("Abgeschlossen");
        return name;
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

    private Task AuslosenAsync(string runde = GRUPPENPHASE, int? teams = null, string? art = "Nach Töpfen") =>
        _auslosung.RundeAuslosenAsync(runde, teams, art);
}
