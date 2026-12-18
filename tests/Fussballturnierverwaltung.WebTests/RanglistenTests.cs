using FluentAssertions;
using Fussballturnierverwaltung.Testdaten;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Ranglistenpflege im Browser (#798, K3–K5): die Abläufe der FlaUI-Klasse <c>RanglistenPflegeTests</c> (anlegen
/// über die Suchbox, umsortieren und entfernen, Punkte, in der Liste suchen, Abschnitte, Pokalsieger, Länder-Rangliste,
/// Löschen mit Rückfrage), je mit Prüfung der Datenbank, dazu das Ziehen mit der Maus (in FlaUI nicht fahrbar). Jeder
/// Test arbeitet mit einer eigenen Rangliste unter eindeutigem Namen; der Seed bleibt unverändert. Die Regeln prüfen
/// <c>RanglistenViewModelTests</c> und <c>RanglistenEintraegeViewModelTests</c>, die Bausteine die bUnit-Tests.</summary>
public sealed class RanglistenTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private static readonly string[] _nationen = ["Spanien", "Frankreich", "England", "Portugal", "Belgien"];

    private BrowserSitzung _sitzung = null!;
    private RanglistenSeite _seite = null!;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _seite = new RanglistenSeite(_sitzung.Seite);
        await _seite.OeffnenAsync();
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Anlegen_UeberDieSuchbox_SpeichertDieReihenfolge()
    {
        var name = RanglistenSeite.EindeutigerName();

        await _seite.AnlegenAsync(name, "Argentinien", "Brasilien", "Marokko");

        await Expect(_seite.Anzahl(name)).ToHaveTextAsync("3 Einträge");
        (await GespeicherteReihenfolgeAsync(name)).Should().Equal("Argentinien", "Brasilien", "Marokko");
        await _seite.Zeile(name).ClickAsync();
        await Expect(_seite.Namen).ToHaveTextAsync(["Argentinien", "Brasilien", "Marokko"]);
    }

    /// <summary>↑/↓, „Auf Rang verschieben“ und „Entfernen“ wirken auf die Markierung; die Ränge stehen fortlaufend in der
    /// Datenbank.</summary>
    [Fact]
    public async Task Umsortieren_UndEntfernen_HaeltDieRaengeFortlaufend()
    {
        var name = await WaehleAnAsync();

        await _seite.MarkierenAsync("Spanien");
        await _seite.Feld("Runter").ClickAsync();
        await Expect(_seite.Namen).ToHaveTextAsync(["Frankreich", "Spanien", "England", "Portugal", "Belgien"]);
        await _seite.MarkierenAsync("Portugal");
        await _seite.Feld("Hoch").ClickAsync();
        await Expect(_seite.Namen).ToHaveTextAsync(["Frankreich", "Spanien", "Portugal", "England", "Belgien"]);
        await _seite.MarkierenAsync("Belgien");
        await _seite.Feld("ZielRang").FillAsync("1");
        await _seite.Feld("AufRang").ClickAsync();
        await Expect(_seite.Namen).ToHaveTextAsync(["Belgien", "Frankreich", "Spanien", "Portugal", "England"]);

        await _seite.MarkierenAsync("Spanien", "England");
        await _seite.Feld("Entfernen").ClickAsync();
        await Expect(_seite.Namen).ToHaveTextAsync(["Belgien", "Frankreich", "Portugal"]);

        await _seite.SpeichernAsync();
        (await GespeicherteReihenfolgeAsync(name)).Should().Equal("Belgien", "Frankreich", "Portugal");
    }

    /// <summary>Ziehen (K3): Ein Eintrag auf einen anderen gelegt rückt an dessen Rang; mehrere markierte ziehen zusammen.</summary>
    [Fact]
    public async Task Ziehen_VerschiebtDieMarkiertenAufDenRangDerZeile()
    {
        var name = await WaehleAnAsync();

        await _seite.MarkierenAsync("Belgien");
        await _seite.Name("Belgien").DragToAsync(_seite.Name("Spanien"));
        await Expect(_seite.Namen).ToHaveTextAsync(["Belgien", "Spanien", "Frankreich", "England", "Portugal"]);

        await _seite.MarkierenAsync("Spanien", "Frankreich");
        await _seite.Name("Spanien").DragToAsync(_seite.Name("Portugal"));
        await Expect(_seite.Namen).ToHaveTextAsync(["Belgien", "England", "Portugal", "Spanien", "Frankreich"]);

        await _seite.SpeichernAsync();
        (await GespeicherteReihenfolgeAsync(name)).Should().Equal("Belgien", "England", "Portugal", "Spanien", "Frankreich");
    }

    /// <summary>Zusatzwert eines Eintrags (#662): bleibt nach Speichern und erneutem Öffnen stehen; ein Klick ins Feld
    /// ändert die Markierung nicht.</summary>
    [Fact]
    public async Task EintragPunkte_WerdenGespeichert_UndKlickInsFeldLaesstDieMarkierung()
    {
        var name = await WaehleAnAsync();
        await Expect(_seite.Punkte("Spanien")).ToHaveValueAsync("0");
        await _seite.MarkierenAsync("Frankreich");

        await _seite.Punkte("Spanien").ClickAsync();
        await Expect(_seite.MarkierteNamen).ToHaveTextAsync(["Frankreich"]);
        await _seite.Punkte("Spanien").FillAsync("1850");
        await _seite.SpeichernAsync();

        await _seite.ErneutOeffnenAsync();
        await _seite.Zeile(name).ClickAsync();
        await Expect(_seite.Punkte("Spanien")).ToHaveValueAsync("1850");
        await Expect(_seite.Punkte("Frankreich")).ToHaveValueAsync("0");
    }

    /// <summary>Die Suche springt zum Treffer und markiert ihn; ein unbekannter Text meldet „kein Treffer“.</summary>
    [Fact]
    public async Task InListeSuchen_MarkiertDenTreffer()
    {
        await WaehleAnAsync();

        await _seite.Feld("InListeSuchen").FillAsync("Portu");
        await Expect(_seite.MarkierteNamen).ToHaveTextAsync(["Portugal"]);

        await _seite.Feld("InListeSuchen").FillAsync("Atlantis");
        await Expect(_seite.Feld("KeinTreffer")).ToBeVisibleAsync();
    }

    /// <summary>Abschnittstabelle (K4): Fehler am Feld, Überhang-Hinweis, Trennbänder, Speichern und Neuladen.</summary>
    [Fact]
    public async Task Abschnitte_TeilenDieListe_UndUngueltigeSperrenDasSpeichern()
    {
        var name = await WaehleAnAsync();
        await _seite.LigapyramideOeffnenAsync();

        await _seite.Feld("AbschnittHinzufuegen").ClickAsync();
        await _seite.AbschnittsFeld("AbschnittName", 0).FillAsync("Oben");
        await _seite.AbschnittsFeld("AbschnittSpielklasse", 0).FillAsync("1");
        await _seite.AbschnittsFeld("AbschnittBisPlatz", 0).FillAsync("2");
        await _seite.Feld("AbschnittHinzufuegen").ClickAsync();
        await _seite.AbschnittsFeld("AbschnittName", 1).FillAsync("Unten");
        await _seite.AbschnittsFeld("AbschnittSpielklasse", 1).FillAsync("3");

        var bisPlatz = _seite.AbschnittsFeld("AbschnittBisPlatz", 1);
        await bisPlatz.FillAsync("2");
        await Expect(bisPlatz).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(_seite.AbschnittsFeld("AbschnittBisPlatz", 0)).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(_seite.Meldungen).ToContainTextAsync("größer sein als beim Abschnitt davor (2)");
        await Expect(_seite.Speichern).ToBeDisabledAsync();

        await bisPlatz.FillAsync("7");
        await Expect(_seite.Hinweis).ToHaveTextAsync("Der letzte Abschnitt reicht bis Platz 7, die Rangliste hat 5 Einträge.");
        await _seite.SpeichernAsync();
        (await GespeicherteAbschnitteAsync(name)).Should().Equal("Oben 1 2", "Unten 3 7");

        await _seite.ErneutOeffnenAsync();
        await _seite.Zeile(name).ClickAsync();
        await Expect(_seite.Tabelle.GetByTestId("Ranglisten.AbschnittBeginn"))
            .ToHaveTextAsync(["Oben · Spielklasse 1", "Unten · Spielklasse 3"]);
        await _seite.LigapyramideOeffnenAsync();
        await Expect(_seite.AbschnittsFeld("AbschnittName", 1)).ToHaveValueAsync("Unten");
        await Expect(_seite.AbschnittsFeld("AbschnittBisPlatz", 1)).ToHaveValueAsync("7");
    }

    [Fact]
    public async Task Pokalsieger_SetzenUndEntfernen_WirdGespeichert()
    {
        const string POKALSIEGER = "VfB Stuttgart";
        var name = await WaehleAnAsync();
        await _seite.LigapyramideOeffnenAsync();

        await _seite.VorschlagWaehlenAsync(_seite.Feld("Pokalsieger"), POKALSIEGER);
        await Expect(_seite.Feld("Pokalsieger")).ToHaveValueAsync(POKALSIEGER);
        await _seite.SpeichernAsync();
        (await GespeicherterPokalsiegerAsync(name)).Should().Be(POKALSIEGER);

        await _seite.LigapyramideOeffnenAsync();
        await _seite.Feld("PokalsiegerEntfernen").ClickAsync();
        await _seite.SpeichernAsync();
        (await GespeicherterPokalsiegerAsync(name)).Should().BeEmpty("der Pokalsieger ist entfernt");
    }

    /// <summary>#729: Eine Länder-Rangliste anlegen – die Art richtet Spaltenkopf und Ligapyramide aus und ist nach dem
    /// Speichern fest. Ohne Namen wird nicht gespeichert.</summary>
    [Fact]
    public async Task Laender_Anlegen_OhneNameAbgelehnt_ArtFestNachDemSpeichern()
    {
        var name = RanglistenSeite.EindeutigerName();
        await _seite.Neu.ClickAsync();
        await _seite.Speichern.ClickAsync();
        await Expect(_seite.Feld("Fehlermeldung")).ToContainTextAsync("Name darf nicht leer sein");

        await _seite.Feld("Art").SelectOptionAsync(new SelectOptionValue { Label = "Länder" });
        await Expect(_seite.Feld("SpaltenKopf")).ToHaveTextAsync("Land");
        await Expect(_seite.Feld("Ligapyramide")).ToHaveCountAsync(0);
        await _seite.Feld("Name").FillAsync(name);
        await _seite.HinzufuegenAsync("Italien");
        await _seite.HinzufuegenAsync("Deutschland");
        await _seite.Speichern.ClickAsync();

        await Expect(_seite.Anzahl(name)).ToHaveTextAsync("2 Einträge");
        (await GespeicherteLaenderAsync(name)).Should().Equal("Italien", "Deutschland");
        await _seite.Zeile(name).ClickAsync();
        await Expect(_seite.Feld("Art")).ToBeDisabledAsync();
        await Expect(_seite.Feld("Art").Locator("option:checked")).ToHaveTextAsync("Länder");
    }

    [Fact]
    public async Task Loeschen_FragtNachUndEntferntErstNachBestaetigung()
    {
        var name = await WaehleAnAsync();

        await _seite.Loeschen.ClickAsync();
        await _sitzung.Seite.GetByTestId("Dialog.Schliessen").ClickAsync();
        await Expect(_seite.Anzahl(name)).ToHaveTextAsync("5 Einträge");

        await _seite.Loeschen.ClickAsync();
        await _sitzung.Seite.GetByTestId("Dialog.Primaer").ClickAsync();
        await Expect(_seite.Zeile(name)).ToHaveCountAsync(0);
        (await server.Datenbank.WertLesenAsync<int>("SELECT COUNT(*) FROM \"Ranglisten\" WHERE \"Name\" = @name", ("name", name)))
            .Should().Be(0);
    }

    // ── Hilfen ────────────────────────────────────────────────────────────────

    /// <summary>Legt eine Nationen-Rangliste per SQL an, lädt die Liste neu und wählt sie.</summary>
    private async Task<string> WaehleAnAsync()
    {
        var name = await TestRanglisten.NationenAnlegenAsync(server.Datenbank, _nationen, "WebTest");
        await _seite.ErneutOeffnenAsync();
        await _seite.Feld("Suche").FillAsync(name);
        await _seite.Zeile(name).ClickAsync();
        await Expect(_seite.Namen).ToHaveCountAsync(_nationen.Length);
        return name;
    }

    private Task<IReadOnlyList<string>> GespeicherteReihenfolgeAsync(string rangliste) => server.Datenbank.SpalteLesenAsync(
        """
        SELECT m."Name" FROM "RanglistenEintraege" e
        JOIN "Ranglisten" r ON r."Id" = e."RanglisteId" JOIN "Mannschaften" m ON m."Id" = e."MannschaftId"
        WHERE r."Name" = @name ORDER BY e."Rang"
        """,
        ("name", rangliste));

    private Task<IReadOnlyList<string>> GespeicherteLaenderAsync(string rangliste) => server.Datenbank.SpalteLesenAsync(
        """
        SELECT l."Name" FROM "LandRanglistenEintraege" e
        JOIN "Ranglisten" r ON r."Id" = e."RanglisteId" JOIN "Laender" l ON l."Id" = e."LandId"
        WHERE r."Name" = @name AND r."Art" = 1 ORDER BY e."Rang"
        """,
        ("name", rangliste));

    private Task<IReadOnlyList<string>> GespeicherteAbschnitteAsync(string rangliste) => server.Datenbank.SpalteLesenAsync(
        """
        SELECT CONCAT(a."Name", ' ', a."Spielklasse", ' ', a."BisPlatz") FROM "RanglistenAbschnitte" a
        JOIN "Ranglisten" r ON r."Id" = a."RanglisteId" WHERE r."Name" = @name ORDER BY a."BisPlatz"
        """,
        ("name", rangliste));

    /// <summary>Name des gespeicherten Pokalsiegers; leer, wenn keiner gesetzt ist.</summary>
    private async Task<string> GespeicherterPokalsiegerAsync(string rangliste) =>
        (await server.Datenbank.SpalteLesenAsync(
            "SELECT m.\"Name\" FROM \"Ranglisten\" r JOIN \"Mannschaften\" m ON m.\"Id\" = r.\"PokalsiegerId\" WHERE r.\"Name\" = @name",
            ("name", rangliste))).SingleOrDefault() ?? string.Empty;
}
