using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Ziehung im Browser (#802): Ziehung von Hand ohne Maus und mit Verlustschutz, wie
/// <c>AuslosungsAnzeigeTests.HandZiehung_PerKlickFlaeche_LostAlleTeamsAus</c>. Welche Ziele ein Schritt anbietet, prüfen
/// <c>ManuelleZiehungTests</c> und <c>HandZiehungAnsichtTests</c>.</summary>
public sealed class ZiehungTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string RANGLISTE = "UEFA-Klub-Koeffizient (Kassies)";
    private const int TEAMS = 8;
    // Der Fortschritt zählt gezogene Teams, auch wenn ihre Gruppe noch aussteht: fertig ist erst die Schlussansage
    private const string FERTIG = "Alle Teams sind gezogen";

    private readonly LangsameVerbindung _verbindung = new();
    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _turniere = null!;
    private AuslosungSeite _auslosung = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "z", _verbindung.AnschliessenAsync);
        _turniere = new TurniereSeite(Seite);
        _auslosung = new AuslosungSeite(Seite);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task VonHand_PerTastatur_ZuruecknehmenAbbrechenUndAbschliessen_MitVerlustschutz()
    {
        var turnier = await _turniere.GruppenturnierAnlegenAsync();
        await AuslosungVorbereitenAsync(turnier, TurniereSeite.GRUPPENPHASE, "Manuell", TEAMS);

        // Vor dem ersten Zug geht nichts verloren (K7), der Fokus steht schon auf dem ersten Ziel (K6)
        await StartenAsync();
        await _auslosung.VerlassenGeschuetztAsync(false);
        await ZiehenAsync();
        await Expect(_auslosung.HandAnsage).ToContainTextAsync("ziehe die Gruppe");
        await _auslosung.VerlassenGeschuetztAsync(true);
        await _auslosung.Befehl("HandZiehungZuruecknehmen").ClickAsync();
        await Expect(_auslosung.HandAnsage).ToContainTextAsync("Ziehe ein Team aus");
        await _auslosung.VerlassenGeschuetztAsync(false);

        // Auch mit der Maus; Abbrechen fragt nach dem ersten Zug und führt zur Vorbereitung zurück
        await _auslosung.HandWaehlbar("Team").First.ClickAsync();
        await _auslosung.VerlassenGeschuetztAsync(true);
        await _auslosung.Befehl("HandZiehungAbbrechen").ClickAsync();
        await Seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(_auslosung.Zuweisung).ToContainTextAsync($"Alle {TEAMS} Teams zugewiesen");
        await _auslosung.VerlassenGeschuetztAsync(false);

        // Der Fokus folgt auch, wenn die Antworten verspätet kommen; ein Test, der nicht auf den Zug wartet, fällt auf (#828)
        await StartenAsync();
        _verbindung.VerzoegerungMs = LangsameVerbindung.LANGSAM_MS;
        await BisZumEndeZiehenAsync();
        await Expect(_auslosung.Befehl("AuslosungAbschliessen")).ToBeFocusedAsync();
        _verbindung.VerzoegerungMs = 0;
        await Seite.Keyboard.PressAsync("Enter");

        await Expect(_auslosung.Kopfzeile).ToContainTextAsync("Abgeschlossen");
        await Expect(_auslosung.ErgebnisTeams).ToHaveCountAsync(TEAMS);
        await _auslosung.VerlassenGeschuetztAsync(false);
        (await server.SpieleAsync(turnier)).Should().Be(12);
    }

    [Fact]
    public async Task TvManuell_WeiterPerEingabetaste_BehaeltDenFokus_RestSofortZeigtDasErgebnis()
    {
        var turnier = await _turniere.GruppenturnierAnlegenAsync();
        await AuslosungVorbereitenAsync(turnier, TurniereSeite.GRUPPENPHASE, "Nach Töpfen", TEAMS);
        await _auslosung.TvModusStartenAsync(manuell: true);
        var gesamt = (await _auslosung.TvFortschritt.InnerTextAsync()).Split(" / ")[1];

        // Vollbild: ohne Menü, „Weiter“ bleibt; Escape beendet es
        await _auslosung.Vollbild.ClickAsync();
        await Expect(_auslosung.Menue).ToBeHiddenAsync();
        await Expect(_auslosung.Weiter).ToBeVisibleAsync();
        await Expect(_auslosung.Vollbild).ToHaveAttributeAsync("aria-pressed", "true");
        await Seite.Keyboard.PressAsync("Escape");
        await Expect(_auslosung.Menue).ToBeVisibleAsync();
        await Expect(_auslosung.Vollbild).ToHaveAttributeAsync("aria-pressed", "false");
        await _auslosung.Vollbild.ClickAsync();
        await Expect(_auslosung.Menue).ToBeHiddenAsync();

        // K1: Einmal klicken, dann nur noch die Eingabetaste; „Weiter“ ist während jedes Schritts gesperrt und behält
        // trotzdem den Fokus. Gedrückt wird erst, wenn er wieder frei ist: Ein Druck in der Sperre ginge ins Leere.
        await _auslosung.Weiter.ClickAsync();
        for (var druck = 0; druck < 12; druck++)
        {
            await Expect(_auslosung.Weiter).ToBeFocusedAsync();
            await Expect(_auslosung.Weiter).ToBeEnabledAsync();
            await Seite.Keyboard.PressAsync("Enter");
        }
        await Expect(_auslosung.Weiter).ToBeFocusedAsync();
        await Expect(_auslosung.TvFortschritt).Not.ToHaveTextAsync($"0 / {gesamt}");
        await Expect(_auslosung.TvFortschritt).Not.ToHaveTextAsync($"1 / {gesamt}");

        // K3: Der Rest sofort; die Auslosung stand schon vor der Ziehung fest. Mit der Ziehung endet das Vollbild.
        await _auslosung.Befehl("ZiehungRestAnzeigen").ClickAsync();
        await Expect(_auslosung.TvAnzeige).ToHaveCountAsync(0);
        await Expect(_auslosung.ErgebnisTeams).ToHaveCountAsync(TEAMS);
        await Expect(_auslosung.Menue).ToBeVisibleAsync();
        (await server.SpieleAsync(turnier)).Should().Be(12);
    }

    /// <summary>K2: die automatische TV-Ziehung in echtem Tempo, mit vier Teams kurz genug für das Zeitbudget.</summary>
    [Fact]
    public async Task TvAutomatisch_KoRunde_LaeuftOhneZutunDurch_WeiterBleibtGesperrt()
    {
        const string KO_RUNDE = "K.o.-Runde";
        var turnier = await _turniere.TurnierMitEinerRundeAnlegenAsync(KO_RUNDE, 4, 2);
        await AuslosungVorbereitenAsync(turnier, KO_RUNDE, "Nach Töpfen", 4);

        await _auslosung.TvModusStartenAsync(manuell: false);

        await Expect(_auslosung.Weiter).ToBeDisabledAsync();
        await Expect(_auslosung.TvFortschritt).ToHaveTextAsync(new Regex("^[1-9]"));
        await Expect(_auslosung.Weiter).ToBeDisabledAsync();
        await Expect(_auslosung.TvAnzeige).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions { Timeout = 20_000 });
        await Expect(Seite.GetByTestId("Auslosung.Paarung")).ToHaveCountAsync(2);
        (await server.SpieleAsync(turnier)).Should().Be(2);
    }

    /// <summary>Neue Auslosung im eben angelegten Turnier (die Seite zeigt es von selbst), Töpfe automatisch befüllt.</summary>
    private async Task AuslosungVorbereitenAsync(string turnier, string runde, string art, int teams)
    {
        await _auslosung.OeffnenAsync();
        await Expect(_auslosung.Turniername).ToHaveTextAsync(turnier);
        await _auslosung.AnlegenAsync(runde, "Ziehung", art);
        await _auslosung.RanglisteWaehlenAsync(RANGLISTE);
        await _auslosung.AutomatischBefuellenAsync();
        await Expect(_auslosung.Zuweisung).ToContainTextAsync($"Alle {teams} Teams zugewiesen");
    }

    private async Task StartenAsync()
    {
        await _auslosung.Befehl("AuslosungDurchfuehren").ClickAsync();
        await Expect(_auslosung.HandFortschritt).ToHaveTextAsync($"0 von {TEAMS} Teams gezogen");
        await Expect(_auslosung.HandWaehlbarImFokus).ToHaveCountAsync(1);
    }

    /// <summary>Eingabetaste auf dem Fokus; fertig, wenn Ansage oder Fortschritt weiter sind.</summary>
    private async Task ZiehenAsync()
    {
        await Expect(_auslosung.HandWaehlbarImFokus).ToHaveCountAsync(1);
        // Nicht InnerText: Der liefert den Titel in Großbuchstaben (CSS), ToHaveText vergleicht den Text im DOM. Beide sind nie
        // gleich, die Prüfung wäre sofort erfüllt und wartete nicht auf den Zug (#828)
        var vorher = await _auslosung.HandBanner.TextContentAsync() ?? "";
        await Seite.Keyboard.PressAsync("Enter");
        await Expect(_auslosung.HandBanner).Not.ToHaveTextAsync(vorher);
    }

    /// <summary>Zieht nur mit der Eingabetaste: Nach jedem Zug steht der Fokus wieder auf einem Ziel (K6). Beim ersten
    /// Schritt mit gesperrter Gruppe geht es per Umschalt+Tab dorthin, und sie nennt ihren Grund (K5).</summary>
    private async Task BisZumEndeZiehenAsync()
    {
        var gesperrtGeprueft = false;
        for (var zug = 0; zug < 4 * TEAMS && !(await _auslosung.HandAnsage.InnerTextAsync()).StartsWith(FERTIG); zug++)
        {
            await Expect(_auslosung.HandWaehlbarImFokus).ToHaveCountAsync(1);
            if (!gesperrtGeprueft && await _auslosung.HandGesperrt("Gruppe").CountAsync() > 0)
            {
                await GesperrteGruppeNenntGrundAsync();
                gesperrtGeprueft = true;
            }
            await ZiehenAsync();
        }
        gesperrtGeprueft.Should().BeTrue("die zweite Mannschaft eines Topfs darf nicht in die Gruppe der ersten");
        await Expect(_auslosung.HandAnsage).ToContainTextAsync(FERTIG);
        await Expect(_auslosung.HandFortschritt).ToHaveTextAsync($"{TEAMS} von {TEAMS} Teams gezogen");
    }

    private async Task GesperrteGruppeNenntGrundAsync()
    {
        var gesperrt = _auslosung.HandGesperrt("Gruppe");
        var grund = await gesperrt.GetAttributeAsync("data-status");
        var fortschritt = await _auslosung.HandFortschritt.InnerTextAsync();
        // Das Ziel des Schritts ist Gruppe B; davor liegt nur die gesperrte Gruppe A, ihre Plätze haben keinen Tabstopp
        await Seite.Keyboard.PressAsync("Shift+Tab");
        await Expect(gesperrt).ToBeFocusedAsync();
        await Seite.Keyboard.PressAsync("Enter");
        await Expect(_auslosung.HandHinweis).ToHaveTextAsync(grund!);
        await Expect(_auslosung.HandFortschritt).ToHaveTextAsync(fortschritt);
        await Seite.Keyboard.PressAsync("Tab");
    }
}
