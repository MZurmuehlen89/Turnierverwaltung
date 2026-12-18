using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Landes-Quoten im Turnierkopf im Browser (#799, K3, K4), Gegenstück zur FlaUI-Klasse
/// <c>KontingenteTests</c>: Speichern und erneutes Öffnen, der Sprung der Meldungsleiste in den zugeklappten Bereich.
/// Was die Zeilen anbieten und rechnen, prüft <c>TurnierQuotenViewModelTests</c>. Das Turnier kommt aus der
/// Conference-League-Vorlage: die einzige Europapokal-Vorlage ohne Kontingente im Seed.</summary>
public sealed class KontingenteTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string BUNDESLIGA = "1 · Bundesliga";

    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _seite = null!;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _seite = new TurniereSeite(_sitzung.Seite);
        await _seite.OeffnenAsync();
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    private ILocator Land(int zeile) => _seite.Feld("LandesQuoteLand").Nth(zeile);
    private ILocator Spielklasse(int zeile) => _seite.Feld("LandesQuoteSpielklasse").Nth(zeile);
    private ILocator AbPlatz(int zeile) => _seite.Feld("LandesQuoteAbPlatz").Nth(zeile);
    private ILocator Anzahl(int zeile) => _seite.Feld("LandesQuoteAnzahl").Nth(zeile);
    private ILocator Ergibt(int zeile) => _seite.Feld("LandesQuoteErgibt").Nth(zeile);

    private async Task LandHinzufuegenAsync(int zeile, string land)
    {
        await _seite.Feld("LandesQuoteHinzufuegen").ClickAsync();
        await TurniereSeite.WaehlenAsync(Land(zeile), land);
        await Expect(TurniereSeite.Gewaehlt(Land(zeile))).ToHaveTextAsync(land);
    }

    /// <summary>Altdaten: Ein von Hand angelegtes Turnier hat keine Runden und damit keine Eingangskapazität.</summary>
    [Fact]
    public async Task TurnierOhneRunden_NimmtKontingenteOhneFehlerUndOhneKapazitaetshinweis()
    {
        var name = TurniereSeite.EindeutigerName();
        await _seite.AnlegenAsync(name);
        await TurniereSeite.WaehlenAsync(_seite.Feld("Mannschaftsart"), "Nur Vereine");
        await _seite.SpeichernAsync();
        await _seite.Feld("QuotenKopf").ClickAsync();

        await LandHinzufuegenAsync(0, "Deutschland");
        await TurniereSeite.WaehlenAsync(Spielklasse(0), BUNDESLIGA);
        await Anzahl(0).FillAsync("4");
        await Expect(Ergibt(0)).ToHaveTextAsync("Bundesliga, Plätze 1–4");

        await Expect(_seite.Meldungen).ToHaveCountAsync(0);
        await Expect(_sitzung.Seite.GetByText("Eingangskapazität")).ToHaveCountAsync(0);
        await _seite.SpeichernAsync();
        (await GespeicherteKontingenteAsync(name)).Should().Be(1);
    }

    /// <summary>Kontingent bis Platz 4 und der Pokalsieger, der dahinter nachrückt; beide bleiben nach Speichern und
    /// erneutem Öffnen, das entfernte ist danach weg.</summary>
    [Fact]
    public async Task Kontingente_BleibenNachSpeichernUndOeffnenErhalten_UndEntfernenWirkt()
    {
        var name = TurniereSeite.EindeutigerName();
        await _seite.AusVorlageAnlegenAsync(name);
        await _seite.Feld("QuotenKopf").ClickAsync();

        await LandHinzufuegenAsync(0, "Deutschland");
        await TurniereSeite.WaehlenAsync(Spielklasse(0), BUNDESLIGA);
        await Anzahl(0).FillAsync("4");
        await Expect(Ergibt(0)).ToHaveTextAsync("Bundesliga, Plätze 1–4");

        await LandHinzufuegenAsync(1, "Deutschland");
        await Expect(TurniereSeite.Gewaehlt(Spielklasse(1))).ToHaveTextAsync(BUNDESLIGA);
        await TurniereSeite.WaehlenAsync(Spielklasse(1), "Pokalsieger");
        await Expect(AbPlatz(1)).ToHaveValueAsync("5");
        await Expect(Ergibt(1)).ToHaveTextAsync("VfB Stuttgart, sonst Bundesliga ab Platz 5");
        await Expect(Anzahl(1)).ToBeDisabledAsync();
        await Expect(_seite.Feld("LandesFreiePlaetze")).ToHaveTextAsync("31 freie Plätze");

        await LandHinzufuegenAsync(2, "Griechenland");
        await Expect(Spielklasse(2)).ToBeDisabledAsync();
        await _seite.Feld("LandesQuoteEntfernen").Nth(2).ClickAsync();
        await Expect(_seite.Feld("LandesQuoteLand")).ToHaveCountAsync(2);
        await _seite.SpeichernAsync();

        await ErneutOeffnenAsync(name, zeilen: 2);
        await Expect(TurniereSeite.Gewaehlt(Spielklasse(0))).ToHaveTextAsync(BUNDESLIGA);
        await Expect(Anzahl(0)).ToHaveValueAsync("4");
        await Expect(TurniereSeite.Gewaehlt(Spielklasse(1))).ToHaveTextAsync("Pokalsieger");
        await Expect(AbPlatz(1)).ToHaveValueAsync("5");
        (await GespeicherteKontingenteAsync(name)).Should().Be(2);

        await _seite.Feld("LandesQuoteEntfernen").Nth(1).ClickAsync();
        await _seite.SpeichernAsync();
        await ErneutOeffnenAsync(name, zeilen: 1);
        await Expect(Ergibt(0)).ToHaveTextAsync("Bundesliga, Plätze 1–4");
        (await GespeicherteKontingenteAsync(name)).Should().Be(1);
    }

    /// <summary>Ein Kontingent, das nicht in die Spielklasse passt, markiert „ab Platz“ und sperrt Speichern; der Klick
    /// in der Meldungsleiste klappt den Bereich auf und setzt den Fokus ins Feld.</summary>
    [Fact]
    public async Task KontingentPasstNicht_DieLeisteSpringtInDenZugeklapptenBereich()
    {
        const string PASST_NICHT = "Deutschland: 20 Team(s) ab Platz 1 passen nicht in Spielklasse 1.";
        await _seite.AusVorlageAnlegenAsync(TurniereSeite.EindeutigerName());
        await _seite.Feld("QuotenKopf").ClickAsync();
        await LandHinzufuegenAsync(0, "Deutschland");
        await TurniereSeite.WaehlenAsync(Spielklasse(0), BUNDESLIGA);

        await Anzahl(0).FillAsync("20");
        await Expect(AbPlatz(0)).ToHaveAccessibleDescriptionAsync(PASST_NICHT);
        await Expect(_seite.Speichern).ToBeDisabledAsync();

        await _seite.Feld("QuotenKopf").ClickAsync();
        await Expect(AbPlatz(0)).ToBeHiddenAsync();
        await Expect(_seite.Feld("QuotenFehler")).ToContainTextAsync("1 Fehler");
        await _seite.Meldungen.ClickAsync();
        await _seite.Meldung(PASST_NICHT).ClickAsync();
        await Expect(_seite.Feld("QuotenKopf")).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(AbPlatz(0)).ToBeFocusedAsync();

        await Anzahl(0).FillAsync("4");
        await Expect(_seite.Meldungen).ToHaveCountAsync(0);
        await _seite.SpeichernAsync();
    }

    /// <summary>Gespeicherte Quoten klappen den Bereich beim Öffnen von selbst auf.</summary>
    private async Task ErneutOeffnenAsync(string name, int zeilen)
    {
        await _seite.ErneutOeffnenAsync();
        await _seite.AuswaehlenAsync(name);
        await Expect(_seite.Feld("LandesQuoteLand")).ToHaveCountAsync(zeilen);
    }

    private Task<long> GespeicherteKontingenteAsync(string name) => server.Datenbank.WertLesenAsync<long>(
        "SELECT COUNT(*) FROM \"LandesQuoten\" q JOIN \"TurnierInstanzen\" i ON i.\"Id\" = q.\"TurnierInstanzId\" WHERE i.\"Name\" = @n",
        ("n", name));
}
