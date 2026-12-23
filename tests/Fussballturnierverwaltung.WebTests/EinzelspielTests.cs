using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Freie Einzelspiel-Simulation im Browser (#805, K6–K8): Wahl über die Suche, Hin- und Rückspiel,
/// Wiederholungsspiel; gespeichert wird nichts. Die Zustände einzeln prüfen die bUnit- und ViewModel-Tests.</summary>
public sealed class EinzelspielTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string HEIM = "Deutschland";
    private const string SPIEL = "Spielbericht.Spiel";
    private const string WIEDERHOLUNG_MIT_LOS = "Historisch: Wiederholungsspiel + Los";
    // Mit festem Seed zieht jedes Rückspiel dieselbe Zufallsfolge: erst andere Gegner und Hinspielstände bringen andere
    // Verläufe, gleich starke spielen gleich (wie im FlaUI-Test, #691)
    private static readonly string[] _gegner = ["Frankreich", "England", "Niederlande", "Dänemark", "Serbien", "Wales", "Island"];
    private static readonly int[] _differenzen = [0, 1, -1, 2, -2];

    private BrowserSitzung _sitzung = null!;
    private EinzelspielSeite _einzel = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _einzel = new EinzelspielSeite(Seite);
        await _einzel.OeffnenAsync();
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Einzelspiel_NachDerWahlZweierMannschaften_ZeigtDenBerichtUndSpeichertNichts()
    {
        var vorher = await ErgebnisseAsync();
        var simulieren = _einzel.Befehl("EinzelspielSimulieren");
        await Expect(simulieren).ToBeDisabledAsync();

        await _einzel.WaehlenAsync(HEIM, HEIM);
        await Expect(simulieren).ToBeDisabledAsync();
        await _einzel.WaehlenAsync(HEIM, "Frankreich");
        await simulieren.ClickAsync();

        await Expect(_einzel.Kopf(SPIEL, "HeimName")).ToHaveTextAsync(HEIM);
        await Expect(_einzel.Kopf(SPIEL, "AuswaertsName")).ToHaveTextAsync("Frankreich");
        await Expect(_einzel.Element("Protokoll")).ToHaveTextAsync($"Spielprotokoll · {HEIM} vs. Frankreich");
        (await ErgebnisseAsync()).Should().Be(vorher);
    }

    [Fact]
    public async Task HinUndRueckspiel_GesamtstandIstDieSummeUndDerSiegerStimmt()
    {
        await _einzel.WaehlenAsync(HEIM, "Frankreich");
        await _einzel.Element("MitRueckspiel").CheckAsync();
        await _einzel.HinspielAsync(3, 1);

        await _einzel.Befehl("RueckspielSimulieren").ClickAsync();

        var rueck = _einzel.Kopf("Einzelspiel.Rueckspiel", "Score");
        await Expect(rueck).ToBeVisibleAsync();
        var (frankreich, deutschland) = Tore(await rueck.InnerTextAsync());
        var (summeHeim, summeAuswaerts) = (3 + deutschland, 1 + frankreich);
        await Expect(_einzel.Kopf("Einzelspiel.Gesamt", "Score")).ToHaveTextAsync($"{summeHeim}:{summeAuswaerts}");
        var sieger = summeHeim > summeAuswaerts ? $"Sieger: {HEIM}"
            : summeHeim < summeAuswaerts ? "Sieger: Frankreich" : "Unentschieden";
        await Expect(_einzel.Element("Sieger")).ToHaveTextAsync(sieger);
    }

    [Fact]
    public async Task Wiederholungsspiel_PlatzhalterNachDemRemis_DerKnopfSpieltEs()
    {
        await _einzel.Element("Regelwerk").SelectOptionAsync(new SelectOptionValue { Label = WIEDERHOLUNG_MIT_LOS });
        await _einzel.Element("MitRueckspiel").CheckAsync();
        var knopf = _einzel.Befehl("WiederholungsspielSimulieren");
        await Expect(knopf).ToBeDisabledAsync();

        await RemisHerbeifuehrenAsync();

        await Expect(_einzel.Element("Sieger")).ToHaveCountAsync(0);
        await Expect(knopf).ToBeEnabledAsync();
        await knopf.ClickAsync();
        await Expect(_einzel.Element("Wiederholungsspiel")).ToBeVisibleAsync();
        await Expect(_einzel.Element("WiederholungsspielAusstehend")).ToHaveCountAsync(0);
        await Expect(_einzel.Element("Sieger")).ToContainTextAsync("Sieger: ");
        await Expect(knopf).ToBeDisabledAsync();
    }

    [Fact]
    public async Task FesterSeed_ZweiSitzungen_LiefernDenselbenBericht()
    {
        await using var zweite = await BrowserSitzung.OeffnenAsync(server, browser, "b");
        var andere = new EinzelspielSeite(zweite.Seite);
        await andere.OeffnenAsync();

        var bericht = await BerichtAsync(_einzel);

        bericht.Should().ContainEquivalentOf("Anpfiff");
        (await BerichtAsync(andere)).Should().Be(bericht);
    }

    [Fact]
    public async Task NurMitDerTastatur_VonDerWahlUeberDasHinspielBisZumSieger()
    {
        await _einzel.Element("Heim").FocusAsync();
        await TippenUndUebernehmenAsync("Heim", HEIM);
        await TabAsync(_einzel.Element("AuswaertsVerband"));
        await TabAsync(_einzel.Element("Auswaerts"));
        await TippenUndUebernehmenAsync("Auswaerts", "Frankreich");
        await TabAsync(_einzel.Element("Regelwerk"));
        await TabAsync(_einzel.Element("MitRueckspiel"));
        await Seite.Keyboard.PressAsync("Space");
        await Expect(_einzel.Element("HinspielHeimTore")).ToBeVisibleAsync();
        await TabAsync(_einzel.Element("Auswaertstorregel"));
        await TabAsync(_einzel.Element("HinspielHeimTore"));
        await Seite.Keyboard.TypeAsync("3");
        await TabAsync(_einzel.Element("HinspielAuswaertsTore"));
        await Seite.Keyboard.TypeAsync("1");
        await TabAsync(_einzel.Element("HinspielUebernehmen"));
        await Seite.Keyboard.PressAsync("Enter");
        await Expect(_einzel.Kopf("Einzelspiel.Gesamt", "Score")).ToHaveTextAsync("3:1");

        await _einzel.Befehl("RueckspielSimulieren").PressAsync("Enter");

        await Expect(_einzel.Element("Sieger")).ToBeVisibleAsync();
        await Expect(_einzel.Element("Rueckspiel").GetByRole(AriaRole.List).First).ToBeVisibleAsync();
    }

    // Die Antworten kommen wie in einem langsamen Netz verzögert an. Überschriebe ein älterer Stand die inzwischen
    // weitergetippte Eingabe, fiele das sonst nur auf langsamen Rechnern auf.
    [Fact]
    public async Task Suchfeld_BeiLangsamerVerbindung_BehaeltDasGetippte()
    {
        var verbindung = new LangsameVerbindung { VerzoegerungMs = LangsameVerbindung.LANGSAM_MS };
        await using var langsam = await BrowserSitzung.OeffnenAsync(server, browser, "langsam", verbindung.AnschliessenAsync);
        var einzel = new EinzelspielSeite(langsam.Seite);
        await einzel.OeffnenAsync();
        await einzel.Element("Auswaerts").ClickAsync();

        await langsam.Seite.Keyboard.TypeAsync("Frankreich", new KeyboardTypeOptions { Delay = 40 });
        await langsam.Seite.Keyboard.PressAsync("Enter");

        await Expect(einzel.Element("Auswaerts")).ToHaveValueAsync("Frankreich");
    }

    // Die offene Liste ist rollbar; ohne tabindex nähme der Browser sie in die Tab-Reihenfolge auf. Sie schließt sich beim
    // Verlassen des Felds und nähme den Fokus mit (#830)
    [Fact]
    public async Task Suchfeld_TabBeiOffenerListe_FuehrtZumNaechstenFeld()
    {
        await _einzel.Element("Heim").FocusAsync();
        await Expect(_einzel.Element("Heim.Vorschlaege")).ToBeVisibleAsync();

        await TabAsync(_einzel.Element("AuswaertsVerband"));

        await Expect(_einzel.Element("Heim.Vorschlaege")).ToHaveCountAsync(0);
        await Expect(_einzel.Element("AuswaertsVerband")).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Suchfeld_EingabetasteUndTabBeiLangsamerVerbindung_FuehrtZumNaechstenFeld()
    {
        var verbindung = new LangsameVerbindung { VerzoegerungMs = LangsameVerbindung.LANGSAM_MS };
        await using var langsam = await BrowserSitzung.OeffnenAsync(server, browser, "langsam", verbindung.AnschliessenAsync);
        var einzel = new EinzelspielSeite(langsam.Seite);
        await einzel.OeffnenAsync();
        await einzel.Element("Heim").FocusAsync();
        await Expect(einzel.Element("Heim.Vorschlaege")).ToBeVisibleAsync();

        await langsam.Seite.Keyboard.TypeAsync(HEIM);
        await langsam.Seite.Keyboard.PressAsync("Enter");
        await langsam.Seite.Keyboard.PressAsync("Tab");

        // Erst die geschlossene Liste zeigt, dass der Server alles verarbeitet hat
        await Expect(einzel.Element("Heim.Vorschlaege")).ToHaveCountAsync(0);
        await Expect(einzel.Element("AuswaertsVerband")).ToBeFocusedAsync();
        await Expect(einzel.Element("Heim")).ToHaveValueAsync(HEIM);
    }

    private async Task TippenUndUebernehmenAsync(string feld, string mannschaft)
    {
        await Seite.Keyboard.TypeAsync(mannschaft);
        await Seite.Keyboard.PressAsync("Enter");
        await Expect(_einzel.Element(feld)).ToHaveValueAsync(mannschaft);
    }

    private async Task TabAsync(ILocator ziel)
    {
        await Seite.Keyboard.PressAsync("Tab");
        await Expect(ziel).ToBeFocusedAsync();
    }

    private static async Task<string> BerichtAsync(EinzelspielSeite einzel)
    {
        await einzel.WaehlenAsync(HEIM, "Frankreich");
        await einzel.Befehl("EinzelspielSimulieren").ClickAsync();
        await Expect(einzel.Kopf(SPIEL, "Score")).ToBeVisibleAsync();
        return await einzel.Karte(SPIEL).InnerTextAsync();
    }

    private async Task RemisHerbeifuehrenAsync()
    {
        var platzhalter = _einzel.Element("WiederholungsspielAusstehend");
        foreach (var gegner in _gegner)
        {
            await _einzel.WaehlenAsync(HEIM, gegner);
            foreach (var differenz in _differenzen)
            {
                await _einzel.HinspielAsync(Math.Max(differenz, 0), Math.Max(-differenz, 0));
                await _einzel.Befehl("RueckspielSimulieren").ClickAsync();
                await Expect(_einzel.Element("Rueckspiel")).ToBeVisibleAsync();
                if (await platzhalter.CountAsync() > 0) return;
            }
        }
        Assert.Fail("kein Gesamt-Remis gefunden");
    }

    private static (int Heim, int Auswaerts) Tore(string stand)
    {
        var teile = stand.Split(':');
        return (int.Parse(teile[0]), int.Parse(teile[1]));
    }

    private Task<long> ErgebnisseAsync() =>
        server.Datenbank.WertLesenAsync<long>("""SELECT COUNT(*) FROM "SpielErgebnisse" """);
}
