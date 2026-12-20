using System.Text.RegularExpressions;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Vorschläge für eingehende Regeln im Browser (#816, K7): die Abläufe der gleichnamigen FlaUI-Klasse. Texte und
/// Optionen der Vorschläge prüft <c>UebergangsVorschlagViewModelTests</c>.</summary>
public sealed class UebergangsVorschlagTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string GRUPPENPHASE = "Gruppenphase";
    private const string HALBFINALE = "Halbfinale";
    private const string FINALE = "Finale";
    private const string ACHTELFINALE = "Achtelfinale";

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
    public async Task Gruppenphase_UngleichmaessigVerteilt_VorschlagUebernehmenSpeichernNeuLaden()
    {
        var name = RundenReiter.EindeutigerName();
        await _runden.TurnierAnlegenAsync(name, 24);
        await _runden.AnlegenAsync(GRUPPENPHASE, "Gruppenphase", 24, 16, gruppen: 6);
        await _runden.AnlegenAsync(ACHTELFINALE, "K.o.-Runde", 16, 8);

        await _runden.Meldungen.ClickAsync();
        await Expect(_runden.Meldung("lassen sich nicht gleichmäßig auf 6 Gruppen verteilen")).ToHaveCountAsync(1);
        await Expect(_runden.Speichern).ToBeDisabledAsync();
        await Expect(_runden.Feld("VorschlagText")).ToHaveTextAsync("Gruppenphase: Platz 1–2 je Gruppe, 4 beste 3. Plätze");
        await Expect(_runden.Feld("VorschlagHinweis")).Not.ToBeEmptyAsync();
        await Expect(_runden.Marke(ACHTELFINALE)).ToHaveTextAsync("Vorschlag · Fehler");
        await Expect(_runden.Marke(GRUPPENPHASE)).ToHaveCountAsync(0);

        await _runden.Feld("VorschlagUebernehmen").ClickAsync();
        await Expect(_runden.Feld("VorschlagText")).ToHaveCountAsync(0);
        await Expect(_runden.Marke(ACHTELFINALE)).ToHaveTextAsync("Regel");
        await Expect(_runden.Meldungen).ToHaveCountAsync(0);
        await _runden.SpeichernAsync();

        await _runden.ErneutOeffnenAsync(name);
        await _runden.AuswaehlenAsync(ACHTELFINALE);
        await Expect(_runden.Marke(ACHTELFINALE)).ToHaveTextAsync("Regel");
        await Expect(_runden.Feld("VorschlagText")).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Vorschlag_EntstehtBeiGleicherAuswahl_BereichKlapptAuf()
    {
        await _runden.TurnierAnlegenAsync(RundenReiter.EindeutigerName(), 8);
        await _runden.AnlegenAsync(GRUPPENPHASE, "Gruppenphase", 8, 4, gruppen: 2);
        await _runden.AnlegenAsync(HALBFINALE, "K.o.-Runde", 4, 2); // bleibt gewählt

        await Expect(_runden.Feld("UebergaengeBereichKopf")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(_runden.Feld("VorschlagText")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task VorschlaegeUebernehmen_LegtAlleAnUndSperrtSichDanach()
    {
        await _runden.TurnierAnlegenAsync(RundenReiter.EindeutigerName(), 8);
        await _runden.AnlegenAsync(GRUPPENPHASE, "Gruppenphase", 8, 4, gruppen: 2);
        await _runden.AnlegenAsync(HALBFINALE, "K.o.-Runde", 4, 2);
        await _runden.AnlegenAsync(FINALE, "Finale", 2, 1);

        await Expect(_runden.VorschlaegeUebernehmen).ToBeEnabledAsync();
        await Expect(_runden.Marke(HALBFINALE)).ToHaveTextAsync("Vorschlag");
        await Expect(_runden.Marke(FINALE)).ToHaveTextAsync("Vorschlag");

        await _runden.VorschlaegeUebernehmen.ClickAsync();

        await Expect(_runden.VorschlaegeUebernehmen).ToBeDisabledAsync();
        await Expect(_runden.Marke(HALBFINALE)).ToHaveTextAsync("Regel");
        await Expect(_runden.Marke(FINALE)).ToHaveTextAsync("Regel");
        await Expect(_runden.Meldungen).ToHaveCountAsync(0);
        await _runden.SpeichernAsync();
    }

    [Fact]
    public async Task MehrereOptionen_SelbstAnlegenUndZweiteUebernehmen()
    {
        await _runden.TurnierAnlegenAsync(RundenReiter.EindeutigerName(), 36);
        await _runden.AnlegenAsync("Ligaphase", "Topf-Liga (Swiss-Modell)", 36, 24);
        await _runden.AnlegenAsync("Playoffs", "K.o.-Runde", 16, 8);
        await Expect(_runden.Feld("VorschlagText")).ToHaveCountAsync(2);
        await Expect(_runden.Feld("VorschlagHerkunft").Nth(1)).ToContainTextAsync("Rechenregel");

        await _runden.Feld("VorschlagSelbstAnlegen").ClickAsync();
        await Expect(TurniereSeite.Gewaehlt(_runden.Feld("RegelZiel"))).ToHaveTextAsync("Playoffs");
        await Expect(TurniereSeite.Gewaehlt(_runden.Feld("RegelQuelle"))).ToHaveTextAsync("");
        await Expect(_runden.Feld("VorschlagText")).ToHaveCountAsync(2);

        await _runden.Feld("VorschlagUebernehmen").Nth(1).ClickAsync();
        await Expect(_runden.Feld("VorschlagText")).ToHaveCountAsync(0);
        await Expect(_runden.Marke("Playoffs")).ToHaveTextAsync(new Regex("^Regel"));
    }
}
