using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Mannschaftspflege im Browser (#797, K2, K3): die fünf Abläufe der FlaUI-Klasse <c>MannschaftsPflegeTests</c>
/// (anlegen, bearbeiten, Feldmarkierung, Löschen mit Rückfrage, Spielweise übernehmen und wählen), je mit Prüfung der
/// Datenbank, dazu das Wappen per Dateiauswahl. Jeder Test legt seine Mannschaft unter eindeutigem Namen selbst an; der Seed
/// bleibt unverändert. Pflichtfelder, Vorgaben und den Rating-Vorschlag prüfen <c>MannschaftenViewModelTests</c> und
/// <c>MannschaftenSeiteTests</c>.</summary>
public sealed class MannschaftenTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string NAME_LEER = "Mannschaftsname darf nicht leer sein.";
    private const string KUERZEL_LEER = "Kürzel darf nicht leer sein.";
    private const string VORSCHLAG = "Vorschlag aus den Ratings: ";
    private const string PASST = "Entspricht dem Vorschlag aus den Ratings.";

    private static readonly byte[] _wappen = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private BrowserSitzung _sitzung = null!;
    private MannschaftenSeite _seite = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _seite = new MannschaftenSeite(_sitzung.Seite);
        await _seite.OeffnenAsync();
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Anlegen_ErscheintMitSeinenWertenInDerListe()
    {
        var name = MannschaftenSeite.EindeutigerName();

        await _seite.AnlegenAsync(name, "WTA", 80);

        var zeile = _seite.Zeile(name);
        await Expect(zeile.GetByTestId("Mannschaften.ListeKurzname")).ToHaveTextAsync("WTA");
        await Expect(zeile.GetByTestId("Mannschaften.ListeOffensiv")).ToHaveTextAsync("80");
        (await server.Datenbank.WertLesenAsync<string>(
            "SELECT \"Kurzname\" || '/' || \"OffensivRating\" FROM \"Mannschaften\" WHERE \"Name\" = @name", ("name", name)))
            .Should().Be("WTA/80", "gespeichert heißt: in der Datenbank");
    }

    [Fact]
    public async Task Bearbeiten_UebernimmtDieAenderungen()
    {
        var name = MannschaftenSeite.EindeutigerName();
        await _seite.AnlegenAsync(name, "WTB", 80);

        await _seite.Zeile(name).ClickAsync();
        await _seite.Feld("Kurzname").FillAsync("WTX");
        await _seite.Feld("Offensiv").FillAsync("55");
        await _seite.Speichern.ClickAsync();

        await Expect(_seite.Zeile(name).GetByTestId("Mannschaften.ListeKurzname")).ToHaveTextAsync("WTX");
        await Expect(_seite.Zeile(name).GetByTestId("Mannschaften.ListeOffensiv")).ToHaveTextAsync("55");
        (await server.Datenbank.WertLesenAsync<string>(
            "SELECT \"Kurzname\" || '/' || \"OffensivRating\" FROM \"Mannschaften\" WHERE \"Name\" = @name", ("name", name)))
            .Should().Be("WTX/55");
        await _seite.Zeile(name).ClickAsync();
        await Expect(_seite.Feld("Kurzname")).ToHaveValueAsync("WTX");
    }

    /// <summary>Feldmarkierung (#595): Der Fehler steht am Feld, und sobald das Feld gültig ist, ist die Markierung weg.</summary>
    [Fact]
    public async Task Feldmarkierung_ZeigtDenFehlerAmFeld_UndVerschwindetMitDerEingabe()
    {
        await _seite.Neu.ClickAsync();

        await FehlerAmFeldAsync(_seite.Feld("Name"), NAME_LEER);
        await FehlerAmFeldAsync(_seite.Feld("Kurzname"), KUERZEL_LEER);
        await Expect(_seite.Speichern).ToBeDisabledAsync();

        await _seite.Feld("Name").FillAsync(MannschaftenSeite.EindeutigerName());

        await Expect(_seite.Feld("Name")).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await FehlerAmFeldAsync(_seite.Feld("Kurzname"), KUERZEL_LEER);

        await _seite.Abbrechen.ClickAsync();
    }

    [Fact]
    public async Task Loeschen_FragtNachUndEntferntErstNachBestaetigung()
    {
        var name = MannschaftenSeite.EindeutigerName();
        await _seite.AnlegenAsync(name, "WTL", 70);

        await _seite.Zeile(name).ClickAsync();
        await _seite.Loeschen.ClickAsync();
        await Seite.GetByTestId("Dialog.Schliessen").ClickAsync();
        await Expect(_seite.Zeile(name)).ToBeVisibleAsync();
        (await Anzahl(name)).Should().Be(1, "Abbrechen lässt die Mannschaft stehen");

        await _seite.Loeschen.ClickAsync();
        await Seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(_seite.Zeile(name)).ToHaveCountAsync(0);
        (await Anzahl(name)).Should().Be(0, "gelöscht heißt: nicht mehr in der Datenbank");
    }

    /// <summary>Spielweise (#667, #677, #669): Der Vorschlag aus den Ratings lässt sich übernehmen, die vier gewählten
    /// Eigenschaften stehen nach dem Speichern und erneuten Öffnen wieder da.</summary>
    [Fact]
    public async Task Spielweise_UebernehmenUndWaehlen_WirdGespeichertUndWiederGezeigt()
    {
        var name = MannschaftenSeite.EindeutigerName();
        await _seite.AnlegenAsync(name, "WTS", 74);
        await _seite.Zeile(name).ClickAsync();
        await Expect(_seite.Speichern).ToBeDisabledAsync();

        await Expect(_seite.Feld("SpielweiseVorschlag")).ToHaveTextAsync(VORSCHLAG + "offensiv");
        await _seite.Feld("VorschlagUebernehmen").ClickAsync();
        await Expect(_seite.Knopf("Grundausrichtung", "Offensiv")).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(_seite.Feld("SpielweiseVorschlag")).ToHaveTextAsync(PASST);
        await Expect(_seite.Feld("VorschlagUebernehmen")).ToHaveCountAsync(0);
        await Expect(_seite.Speichern).ToBeEnabledAsync();

        await _seite.Knopf("Grundausrichtung", "SehrDefensiv").ClickAsync();
        await _seite.Knopf("Flexibilitaet", "Starr").ClickAsync();
        await _seite.Knopf("Kondition", "Schwach").ClickAsync();
        await _seite.Knopf("Nervenstaerke", "Stark").ClickAsync();
        await _seite.Speichern.ClickAsync();
        await Expect(_seite.Speichern).ToBeDisabledAsync();

        (await server.Datenbank.WertLesenAsync<string>(
            "SELECT \"Grundausrichtung\" || '/' || \"Flexibilitaet\" || '/' || \"Kondition\" || '/' || \"Nervenstaerke\" " +
            "FROM \"Mannschaften\" WHERE \"Name\" = @name", ("name", name))).Should().Be("-2/-1/-1/1");

        await Seite.ReloadAsync();
        await _seite.OeffnenAsync();
        await _seite.Feld("Suche").FillAsync(name); // die lange Liste baut nur sichtbare Zeilen: erst eingrenzen
        await _seite.Zeile(name).ClickAsync();
        await Expect(_seite.Knopf("Grundausrichtung", "SehrDefensiv")).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(_seite.Knopf("Flexibilitaet", "Starr")).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(_seite.Knopf("Kondition", "Schwach")).ToHaveAttributeAsync("aria-checked", "true");
        await Expect(_seite.Knopf("Nervenstaerke", "Stark")).ToHaveAttributeAsync("aria-checked", "true");
    }

    /// <summary>K3: Das Wappen kommt per Dateiauswahl ins Formular (Vorschau über <c>/bild/…</c>), nach dem Speichern liegen
    /// die Bytes in der Datenbank, „Entfernen“ ist ohne Bild gesperrt.</summary>
    [Fact]
    public async Task Wappen_PerDateiauswahlSetzen_Speichern_BytesInDerDatenbank()
    {
        var name = MannschaftenSeite.EindeutigerName();
        await _seite.Neu.ClickAsync();
        await _seite.Feld("Name").FillAsync(name);
        await _seite.Feld("Kurzname").FillAsync("WTW");
        await Expect(_seite.Feld("WappenEntfernen")).ToBeDisabledAsync();

        await _seite.Feld("WappenWaehlen").ClickAsync();
        await Seite.GetByTestId("BildAuswahl.Datei").SetInputFilesAsync(
            new FilePayload { Name = "wappen.png", MimeType = "image/png", Buffer = _wappen });

        await Expect(Seite.GetByTestId("BildAuswahl")).ToHaveCountAsync(0);
        await Expect(_seite.Formular.Locator("img[src^='/bild/']")).ToBeVisibleAsync();
        await Expect(_seite.Feld("WappenEntfernen")).ToBeEnabledAsync();
        await _seite.Speichern.ClickAsync();
        await Expect(_seite.Zeile(name).Locator("img[src^='/bild/']")).ToHaveCountAsync(1);

        (await server.Datenbank.WertLesenAsync<long>(
            "SELECT length(\"Wappen\") FROM \"Mannschaften\" WHERE \"Name\" = @name", ("name", name))).Should().Be(_wappen.Length);
    }

    private async Task FehlerAmFeldAsync(ILocator feld, string text)
    {
        await Expect(feld).ToHaveAttributeAsync("aria-invalid", "true");
        var fehlerId = await feld.GetAttributeAsync("aria-describedby");
        await Expect(Seite.Locator($"#{fehlerId}")).ToHaveTextAsync(text);
    }

    private Task<long> Anzahl(string name) =>
        server.Datenbank.WertLesenAsync<long>("SELECT COUNT(*) FROM \"Mannschaften\" WHERE \"Name\" = @name", ("name", name));
}
