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

    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _turniere = null!;
    private AuslosungSeite _auslosung = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser, "z");
        _turniere = new TurniereSeite(Seite);
        _auslosung = new AuslosungSeite(Seite);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task VonHand_PerTastatur_ZuruecknehmenAbbrechenUndAbschliessen_MitVerlustschutz()
    {
        var turnier = await _turniere.GruppenturnierAnlegenAsync();
        await _auslosung.OeffnenAsync();
        await Expect(_auslosung.Turniername).ToHaveTextAsync(turnier);
        await _auslosung.AnlegenAsync(TurniereSeite.GRUPPENPHASE, "Von Hand", "Manuell");
        await _auslosung.RanglisteWaehlenAsync(RANGLISTE);
        await _auslosung.AutomatischBefuellenAsync();
        await Expect(_auslosung.Zuweisung).ToContainTextAsync($"Alle {TEAMS} Teams zugewiesen");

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

        await StartenAsync();
        await BisZumEndeZiehenAsync();
        await Expect(_auslosung.Befehl("AuslosungAbschliessen")).ToBeFocusedAsync();
        await Seite.Keyboard.PressAsync("Enter");

        await Expect(_auslosung.Kopfzeile).ToContainTextAsync("Abgeschlossen");
        await Expect(_auslosung.ErgebnisTeams).ToHaveCountAsync(TEAMS);
        await _auslosung.VerlassenGeschuetztAsync(false);
        (await server.SpieleAsync(turnier)).Should().Be(12);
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
        var vorher = await _auslosung.HandBanner.InnerTextAsync();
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
