using Fussballturnierverwaltung.Testdaten;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Einzelne Felder des Rundenformulars im Browser (#816, K4, K5): die Abläufe der FlaUI-Klassen
/// <c>TopfregelTests</c>, <c>PunkteuebernahmeFormularTests</c> und <c>KoRegelwerkAuswahlTests</c>.</summary>
public sealed class RundenFelderTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string NACH_RANGLISTE = "Nach Rangliste";
    private const string MEISTER_REGEL = "Titelverteidiger und Meister der Top-Länder";
    private const string DATUM = " (01.01.2026)";

    private BrowserSitzung _sitzung = null!;
    private RundenReiter _runden = null!;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _runden = new RundenReiter(_sitzung.Seite);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Topfregel_GesperrtOhneRangliste_DritteRegelBrauchtLaenderRangliste()
    {
        var laender = await TestRanglisten.LaenderAnlegenAsync(server.Datenbank, ["England", "Italien", "Spanien"], "WebTest");
        var mannschaften = await TestRanglisten.NationenAnlegenAsync(server.Datenbank, ["Spanien", "Frankreich"], "WebTest");
        await new TurniereSeite(_sitzung.Seite).OeffnenAsync();
        await _runden.TurnierAnlegenAsync(RundenReiter.EindeutigerName(), 8);
        await _runden.AnlegenAsync("Ligarunde", "Liga", 4, 2);
        await _runden.KlappbereichOeffnenAsync("AuslosungBereich");

        await Expect(_runden.Feld("Topfregel")).ToBeDisabledAsync();
        await Expect(TurniereSeite.Gewaehlt(_runden.Feld("Topfregel"))).ToHaveTextAsync(NACH_RANGLISTE);
        await Expect(_runden.Feld("LaenderRangliste")).ToHaveCountAsync(0);

        await TurniereSeite.WaehlenAsync(_runden.Feld("StandardRangliste"), mannschaften + DATUM);
        await Expect(_runden.Feld("Topfregel")).ToBeEnabledAsync();
        await TurniereSeite.WaehlenAsync(_runden.Feld("Topfregel"), MEISTER_REGEL);
        await TurniereSeite.WaehlenAsync(_runden.Feld("LaenderRangliste"), laender + DATUM);
        await _runden.Feld("MeisterTopLaenderAnzahl").FillAsync("2");

        await Expect(_runden.Meldungen).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Punkteuebernahme_AusDerVorlage_WirdUmgestelltGespeichertUndBleibtNachDemNeuLaden()
    {
        const string CHAMPIONS = "Champions-Play-offs";
        const string HALBIERT = "halbiert, aufgerundet (Belgien)";
        const string ALLE = "alle Punkte";
        var turniere = new TurniereSeite(_sitzung.Seite);
        await turniere.OeffnenAsync();
        var name = RundenReiter.EindeutigerName();
        await turniere.AusVorlageAnlegenAsync(name, "Belgische Pro League", "16 Teams · Play-offs 2024/25");
        await _runden.OeffnenAsync();
        await _runden.AuswaehlenAsync(CHAMPIONS);
        var feld = _runden.Feld("Punkteuebernahme");
        await Expect(TurniereSeite.Gewaehlt(feld)).ToHaveTextAsync(HALBIERT);

        await TurniereSeite.WaehlenAsync(feld, ALLE);
        await Expect(TurniereSeite.Gewaehlt(feld)).ToHaveTextAsync(ALLE);
        await _runden.SpeichernAsync();

        await _runden.ErneutOeffnenAsync(name);
        await _runden.AuswaehlenAsync(CHAMPIONS);
        await Expect(TurniereSeite.Gewaehlt(feld)).ToHaveTextAsync(ALLE);
    }

    [Fact]
    public async Task KoRunde_RundenartwechselSetztEinRegelwerkOhneVerfahrenZurueck()
    {
        var ohneVerfahren = RundenReiter.EindeutigerName();
        var regelwerke = new RegelwerkeSeite(_sitzung.Seite);
        await regelwerke.OeffnenAsync();
        await regelwerke.NeuMitNamenAsync(ohneVerfahren);
        await Befehlsleiste.SpeichernAsync(_sitzung.Seite);
        await new TurniereSeite(_sitzung.Seite).OeffnenAsync();
        await _runden.TurnierAnlegenAsync(RundenReiter.EindeutigerName(), 4);
        await _runden.AnlegenAsync("Ligarunde", "Liga", 4, 2);
        var regelwerk = _runden.Feld("Regelwerk");
        await TurniereSeite.WaehlenAsync(regelwerk, ohneVerfahren);
        await Expect(TurniereSeite.Gewaehlt(regelwerk)).ToHaveTextAsync(ohneVerfahren);

        await TurniereSeite.WaehlenAsync(_runden.Feld("Rundenart"), "K.o.-Runde");

        await Expect(TurniereSeite.Gewaehlt(regelwerk)).ToHaveTextAsync("— Turnierstandard —");
    }
}
