using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Turnierliste und Turnierkopf im Browser (#799, K2, K4, K6): die Abläufe der FlaUI-Klasse
/// <c>TurnierkopfVonHandTests</c> (Pflichtfelder und Speichern, Feldfehler mit Sprung, Titelverteidiger, Löschen mit
/// Rückfrage) je mit Prüfung der Datenbank, dazu das Durchsteppen der Liste mit den Pfeiltasten. Jeder Test arbeitet mit
/// einem eigenen Turnier; der Seed bleibt unverändert. Die Regeln prüft <c>TurnierkopfViewModelTests</c>.</summary>
public sealed class TurnierkopfTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const string NAME_LEER = "Turniername darf nicht leer sein.";
    private const string SAISON_LEER = "Saison/Jahr darf nicht leer sein.";
    private const string ENDE_VOR_START = "Endjahr darf nicht vor dem Startjahr liegen.";

    private BrowserSitzung _sitzung = null!;
    private TurniereSeite _seite = null!;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _seite = new TurniereSeite(_sitzung.Seite);
        await _seite.OeffnenAsync();
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Pflichtfelder_WerdenGemeldet_UndAenderungenBleibenGespeichert()
    {
        var name = TurniereSeite.EindeutigerName();
        await _seite.Neu.ClickAsync();
        await Expect(_seite.Meldungen).ToContainTextAsync("2 Fehler");
        await _seite.Meldungen.ClickAsync();
        await Expect(_seite.Meldung(NAME_LEER)).ToBeVisibleAsync();
        await Expect(_seite.Meldung(SAISON_LEER)).ToBeVisibleAsync();
        await Expect(_seite.Speichern).ToBeDisabledAsync();

        await _seite.Feld("Name").FillAsync(name);
        await _seite.Feld("Saison").FillAsync("2027");
        await _seite.Feld("Mannschaftsanzahl").FillAsync("8");
        await Expect(_seite.Meldungen).ToHaveCountAsync(0);
        await _seite.SpeichernAsync();

        await Expect(_seite.Feld("Name")).ToHaveValueAsync(name);
        await _seite.Feld("Variante").FillAsync("von Hand");
        await _seite.Feld("DynamischeTeamstaerke").CheckAsync();
        await _seite.SpeichernAsync();

        await _seite.ErneutOeffnenAsync();
        await _seite.AuswaehlenAsync(name);
        await Expect(_seite.Feld("Saison")).ToHaveValueAsync("2027");
        await Expect(_seite.Feld("Mannschaftsanzahl")).ToHaveValueAsync("8");
        await Expect(_seite.Feld("Variante")).ToHaveValueAsync("von Hand");
        await Expect(_seite.Feld("DynamischeTeamstaerke")).ToBeCheckedAsync();
        (await server.Datenbank.WertLesenAsync<bool>(
            "SELECT \"DynamischeTeamstaerkeAktiv\" FROM \"TurnierInstanzen\" WHERE \"Name\" = @n AND \"Variante\" = 'von Hand'", ("n", name)))
            .Should().BeTrue();
    }

    [Fact]
    public async Task Feldfehler_StehtAmFeld_UndDieLeisteSpringtHin()
    {
        await _seite.Neu.ClickAsync();
        await Expect(_seite.Feld("Name")).ToHaveAccessibleDescriptionAsync(NAME_LEER);
        await Expect(_seite.Feld("Saison")).ToHaveAccessibleDescriptionAsync(SAISON_LEER);

        await _seite.Feld("Name").FillAsync(TurniereSeite.EindeutigerName());
        await _seite.Feld("Saison").FillAsync("2027");
        await _seite.Feld("Startjahr").FillAsync("2027");
        await _seite.Feld("Endjahr").FillAsync("2026");
        await Expect(_seite.Feld("Endjahr")).ToHaveAccessibleDescriptionAsync(ENDE_VOR_START);
        await Expect(_seite.Feld("Startjahr")).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(_seite.Feld("Name")).Not.ToHaveAttributeAsync("aria-invalid", "true");

        await _seite.Meldungen.ClickAsync();
        await _seite.Meldung(ENDE_VOR_START).ClickAsync();
        await Expect(_seite.Feld("Endjahr")).ToBeFocusedAsync();

        await _seite.Abbrechen.ClickAsync();
        await Expect(_seite.Meldungen).ToHaveCountAsync(0);
    }

    [Fact]
    public async Task Titelverteidiger_HinzufuegenEntfernenUndSpeichern()
    {
        var name = TurniereSeite.EindeutigerName();
        await _seite.AnlegenAsync(name);
        var auswahlen = _seite.Feld("TitelverteidigerAuswahl");

        await _seite.Feld("TitelGastgeberKopf").ClickAsync();
        await _seite.Feld("TitelverteidigerHinzufuegen").ClickAsync();
        await TurniereSeite.WaehlenAsync(auswahlen.Nth(0), "Spanien");
        await _seite.Feld("TitelverteidigerHinzufuegen").ClickAsync();
        await TurniereSeite.WaehlenAsync(auswahlen.Nth(1), "Frankreich");
        await Expect(_seite.Feld("TitelGastgeberZusammenfassung")).ToContainTextAsync("Spanien");
        await _seite.Feld("TitelverteidigerEntfernen").Nth(0).ClickAsync();
        await Expect(auswahlen).ToHaveCountAsync(1);
        await _seite.SpeichernAsync();

        await _seite.ErneutOeffnenAsync();
        await _seite.AuswaehlenAsync(name);
        // Mit Werten ist der Bereich beim Öffnen schon aufgeklappt
        await Expect(auswahlen).ToHaveCountAsync(1);
        await Expect(TurniereSeite.Gewaehlt(auswahlen)).ToHaveTextAsync("Frankreich");
        (await server.Datenbank.SpalteLesenAsync(
            """
            SELECT m."Name" FROM "TurnierTitelverteidiger" t
            JOIN "Mannschaften" m ON m."Id" = t."MannschaftId"
            JOIN "TurnierInstanzen" i ON i."Id" = t."TurnierInstanzId" WHERE i."Name" = @n
            """, ("n", name))).Should().Equal("Frankreich");
    }

    /// <summary>#856 K7: Die Sperre während des Neuladens nimmt dem Statusfeld den Fokus, er kommt danach zurück.</summary>
    [Fact]
    public async Task Statuswechsel_PerTastatur_BehaeltDenFokusImStatusfeld()
    {
        var name = TurniereSeite.EindeutigerName();
        await _seite.AnlegenAsync(name);
        await _seite.AuswaehlenAsync(name);
        var status = _seite.Feld("Status");

        // Der Name steht schon, bevor die Sperre fällt: ein gesperrtes Feld nimmt keinen Fokus an
        await Expect(_sitzung.Seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
        await Expect(status).ToBeEnabledAsync();
        await status.FocusAsync();
        await Expect(status).ToBeFocusedAsync();
        await TurniereSeite.WaehlenAsync(status, "Auslosung"); // Pfeiltasten ändern ein geschlossenes select headless nicht

        await Expect(TurniereSeite.Gewaehlt(status)).ToHaveTextAsync("Auslosung");
        await Expect(_sitzung.Seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
        await Expect(status).ToBeEnabledAsync();
        await Expect(status).ToBeFocusedAsync();
    }

    [Fact]
    public async Task Seitenwechsel_BehaeltDasGewaehlteTurnier()
    {
        var gewaehlt = TurniereSeite.EindeutigerName();
        await _seite.AnlegenAsync(gewaehlt);
        await _seite.AnlegenAsync(TurniereSeite.EindeutigerName());
        await _seite.Zeile(gewaehlt).ClickAsync();
        await Expect(_seite.Feld("Name")).ToHaveValueAsync(gewaehlt);

        await _sitzung.Seite.GetByTestId("Navigation.Mannschaften").ClickAsync();
        await Expect(_seite.Formular).ToHaveCountAsync(0);
        await _seite.OeffnenAsync();

        await Expect(_seite.Feld("Name")).ToHaveValueAsync(gewaehlt);
    }

    [Fact]
    public async Task Loeschen_FragtNachUndEntferntErstNachBestaetigung()
    {
        var name = TurniereSeite.EindeutigerName();
        await _seite.AnlegenAsync(name);
        await _seite.AuswaehlenAsync(name);
        var seite = _sitzung.Seite;

        await _seite.Loeschen.ClickAsync();
        await Expect(seite.GetByTestId("Dialog")).ToContainTextAsync(name);
        await seite.GetByTestId("Dialog.Schliessen").ClickAsync();
        await Expect(_seite.Zeile(name)).ToBeVisibleAsync();

        await _seite.Loeschen.ClickAsync();
        await seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(_seite.Zeile(name)).ToHaveCountAsync(0);
        await Expect(seite.GetByTestId("Turnierkopf.Fehlermeldung")).ToHaveCountAsync(0);
        (await server.Datenbank.WertLesenAsync<long>("SELECT COUNT(*) FROM \"TurnierInstanzen\" WHERE \"Name\" = @n", ("n", name)))
            .Should().Be(0);
    }

    /// <summary>Schmal gestapelt ist die Listenkarte so hoch wie ihr Inhalt; die 280 px sind eine Spaltenbreite und gelten
    /// nur nebeneinander.</summary>
    [Fact]
    public async Task SchmalesFenster_DieListenkarteIstNurSoHochWieIhrInhalt()
    {
        var seite = _sitzung.Seite;
        await seite.SetViewportSizeAsync(500, 800);
        await seite.GetByTestId("Turniere.Suche").FillAsync("gibt es nicht");
        await Expect(_seite.ListeNamen).ToHaveCountAsync(0);

        (await seite.Locator(".turniere-liste").BoundingBoxAsync())!.Height.Should().BeLessThan(260);
    }

    /// <summary>K6: Schnelles Durchsteppen lädt Turnier um Turnier; die Ladevorgänge dürfen sich nicht auf demselben
    /// DbContext überholen („A second operation was started …“ stünde als Fehlermeldung in der Leiste).</summary>
    [Fact]
    public async Task Pfeiltasten_DurchDieVorlagen_ZeigenAmEndeDasGewaehlteTurnierOhneFehler()
    {
        var seite = _sitzung.Seite;
        var ansicht = seite.GetByTestId("Turniere.AnsichtVorlagen");
        await ansicht.ClickAsync();
        // Erst dann steht die Vorlagenliste da: vorher läse InnerText unten noch die Turniere anderer Tests
        await Expect(ansicht).ToHaveAttributeAsync("aria-checked", "true");
        var zeilen = _seite.Liste.GetByRole(AriaRole.Option);
        await zeilen.First.ClickAsync();
        await Expect(_seite.Feld("Name")).ToHaveValueAsync(await _seite.ListeNamen.First.InnerTextAsync());

        for (var i = 0; i < 12; i++) await _seite.Liste.PressAsync("ArrowDown");

        var ziel = zeilen.Nth(12);
        await Expect(ziel).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(_seite.Feld("Name")).ToHaveValueAsync(await _seite.ListeNamen.Nth(12).InnerTextAsync());
        // Gleichnamige Vorlagen unterscheidet die zweite Zeile: die Variante, ohne sie „Vorlage“
        var zweiteZeile = await ziel.Locator(".nebentext").InnerTextAsync();
        await Expect(_seite.Feld("Variante")).ToHaveValueAsync(zweiteZeile == "Vorlage" ? "" : zweiteZeile);
        await Expect(seite.GetByTestId("Hauptfenster.Ladezustand")).ToHaveAttributeAsync("data-status", "Bereit");
        await Expect(seite.GetByTestId("Turnierkopf.Fehlermeldung")).ToHaveCountAsync(0);
        await Expect(seite.Locator("#blazor-error-ui")).ToBeHiddenAsync();
    }
}
