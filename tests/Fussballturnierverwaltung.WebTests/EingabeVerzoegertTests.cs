using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Eingabefelder bei verzögerter Antwort (#829, K1–K9), je Feldbaustein einmal. Aufgebaut wird ohne Verzögerung,
/// erst dann kommen die Antworten wie in einem langsamen Netz an. Getippt wird Taste für Taste: <c>FillAsync</c> meldet nur
/// eine Eingabe und fände den Fehler nicht.</summary>
public sealed class EingabeVerzoegertTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private const int TASTENABSTAND_MS = 40;

    private readonly LangsameVerbindung _verbindung = new();
    private BrowserSitzung _sitzung = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync() =>
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser, vorbereitung: _verbindung.AnschliessenAsync);

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    /// <summary>#855: Zeichnet die Seite nicht nach, weil zu viele Pakete unbestätigt sind, rechnete die Liste vom alten
    /// Stand und verschluckte Schritte.</summary>
    [Fact]
    public async Task AuswahlListe_GehtJedePfeiltasteMit()
    {
        const int SCHRITTE = 12;
        var turniere = new TurniereSeite(Seite);
        await turniere.OeffnenAsync();
        var ansicht = Seite.GetByTestId("Turniere.AnsichtVorlagen");
        await ansicht.ClickAsync();
        await Expect(ansicht).ToHaveAttributeAsync("aria-checked", "true");
        var zeilen = turniere.Liste.GetByRole(AriaRole.Option);
        await zeilen.First.ClickAsync();
        await Expect(turniere.Feld("Name")).ToHaveValueAsync(await turniere.ListeNamen.First.InnerTextAsync());

        _verbindung.VerzoegerungMs = 2 * LangsameVerbindung.LANGSAM_MS;
        for (var i = 0; i < SCHRITTE; i++) await turniere.Liste.PressAsync("ArrowDown");

        await Expect(zeilen.Nth(SCHRITTE)).ToHaveAttributeAsync("aria-selected", "true");
        await Expect(turniere.Feld("Name")).ToHaveValueAsync(await turniere.ListeNamen.Nth(SCHRITTE).InnerTextAsync());
    }

    [Fact]
    public async Task TextFeld_Einzeilig_BehaeltDasGetippte()
    {
        var turniere = new TurniereSeite(Seite);
        await turniere.OeffnenAsync();
        await turniere.Neu.ClickAsync();

        await TippenAsync(turniere.Feld("Name"), "Langsame Verbindung 2027");

        await Expect(turniere.Feld("Name")).ToHaveValueAsync("Langsame Verbindung 2027");
        await SpeichernOhneVerzoegerungAsync(turniere.Feld("Saison"), "2027", turniere.Speichern);
        await Expect(turniere.Zeile("Langsame Verbindung 2027")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task TextFeld_Mehrzeilig_BehaeltDasGetippte()
    {
        var regelwerke = await NeuesRegelwerkAsync();
        var feld = Seite.GetByTestId("Regelwerke.Beschreibung");

        await TippenAsync(feld, "Erste Zeile\nZweite Zeile");

        await Expect(feld).ToHaveValueAsync("Erste Zeile\nZweite Zeile");
        var name = RegelwerkeSeite.EindeutigerName();
        await SpeichernOhneVerzoegerungAsync(regelwerke.Name, name, regelwerke.Speichern);
        await Expect(regelwerke.Eintrag(name)).ToBeVisibleAsync();
        (await GespeichertAsync("""SELECT "Beschreibung" FROM "Regelwerke" WHERE "Name" = @name""", name))
            .Should().Be("Erste Zeile\nZweite Zeile");
    }

    [Fact]
    public async Task TextFeld_Grossbuchstaben_BehaeltDasGetippte_UndZeigtEsGross()
    {
        var seite = new LaenderUndVerbaendeSeite(Seite);
        await seite.OeffnenAsync();
        await seite.VerbaendeReiterAsync();
        await seite.Neu.ClickAsync();
        var name = LaenderUndVerbaendeSeite.EindeutigerName();
        await seite.Feld("Verbaende.Name").FillAsync(name);
        var kuerzel = LaenderUndVerbaendeSeite.Kuerzel();

        await TippenAsync(seite.Feld("Verbaende.Kurzname"), kuerzel.ToLowerInvariant());
        await Seite.Keyboard.PressAsync("Tab");

        await Expect(seite.Feld("Verbaende.Kurzname")).ToHaveValueAsync(kuerzel);
        await seite.Speichern.ClickAsync();
        await Expect(seite.Zeile("Verbaende", name).GetByTestId("Verbaende.ListeKurzname")).ToHaveTextAsync(kuerzel);
    }

    [Fact]
    public async Task ZahlFeld_BehaeltDasGetippte_LeerZeigtBeimVerlassenDenWert()
    {
        await NeuesRegelwerkAsync();
        var feld = Seite.GetByTestId("Regelwerke.PunkteSieg");

        await TippenAsync(feld, "123456");
        await Expect(feld).ToHaveValueAsync("123456");

        await Seite.Keyboard.PressAsync("Control+a");
        await Seite.Keyboard.PressAsync("Delete");
        await _verbindung.AbwartenAsync();
        await Expect(feld).ToHaveValueAsync("");
        await Seite.Keyboard.PressAsync("Tab");
        await Expect(feld).ToHaveValueAsync("123456");
    }

    [Fact]
    public async Task OptionalesZahlFeld_BehaeltDasGetippte_UndBleibtLeer()
    {
        var ranglisten = new RanglistenSeite(Seite);
        await ranglisten.OeffnenAsync();
        await ranglisten.Neu.ClickAsync();
        await ranglisten.LigapyramideOeffnenAsync();
        var feld = ranglisten.Feld("Profigrenze");

        await TippenAsync(feld, "123456");
        await Expect(feld).ToHaveValueAsync("123456");
        // Die Kopfzeile fasst den Stand des ViewModels zusammen
        await Expect(ranglisten.LigapyramideKopf).ToContainTextAsync("Profigrenze Spielklasse 123456");

        await Seite.Keyboard.PressAsync("Control+a");
        await Seite.Keyboard.PressAsync("Delete");
        await Seite.Keyboard.PressAsync("Tab");
        await _verbindung.AbwartenAsync();
        await Expect(feld).ToHaveValueAsync("");
        await Expect(ranglisten.LigapyramideKopf).Not.ToContainTextAsync("Profigrenze Spielklasse");
    }

    [Fact]
    public async Task DatumFeld_BehaeltDasGetippte()
    {
        var ranglisten = new RanglistenSeite(Seite);
        await ranglisten.OeffnenAsync();
        await ranglisten.Neu.ClickAsync();
        var feld = ranglisten.Feld("Datum");

        await TippenAsync(feld, "11.11.2027");
        await Seite.Keyboard.PressAsync("Tab");
        await _verbindung.AbwartenAsync();

        await Expect(feld).ToHaveValueAsync("11.11.2027");
        var name = RanglistenSeite.EindeutigerName();
        await SpeichernOhneVerzoegerungAsync(ranglisten.Feld("Name"), name, ranglisten.Speichern);
        await Expect(ranglisten.Zeile(name)).ToContainTextAsync("11.11.2027");
    }

    [Fact]
    public async Task ZeitFeld_BehaeltDasGetippte()
    {
        await Seite.GetByTestId("Navigation.Benutzer").ClickAsync();
        await Seite.GetByTestId("Befehlsleiste.Neu").ClickAsync();
        var name = "Zeit " + Guid.NewGuid().ToString("N")[..8];
        await Seite.GetByTestId("Benutzer.Name").FillAsync(name);
        await Seite.GetByTestId("Benutzer.FristDatum").FillAsync("11.11.2099");
        await Seite.GetByTestId("Benutzer.FristDatum").PressAsync("Tab");
        var feld = Seite.GetByTestId("Benutzer.FristZeit");

        await TippenAsync(feld, "18:45");
        await Seite.Keyboard.PressAsync("Tab");
        await _verbindung.AbwartenAsync();

        await Expect(feld).ToHaveValueAsync("18:45");
        _verbindung.VerzoegerungMs = 0;
        await Seite.GetByTestId("Befehlsleiste.Speichern").ClickAsync();
        await Expect(Seite.GetByText("bis 11.11.2099 18:45")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task TorFeld_BehaeltDasGetippte()
    {
        var spielplan = await ErstesGruppenspielAsync();
        var feld = spielplan.Feld("HeimTore");

        // Zwei Stellen passen ins Feld: die zweite wird gleich wieder ersetzt, damit nach der ersten Antwort noch getippt wird
        _verbindung.VerzoegerungMs = LangsameVerbindung.LANGSAM_MS;
        await feld.FocusAsync();
        foreach (var taste in (string[])["1", "2", "Backspace", "3", "Backspace", "4"])
        {
            await Seite.Keyboard.PressAsync(taste, new KeyboardPressOptions { Delay = TASTENABSTAND_MS * 2 });
        }
        await _verbindung.AbwartenAsync();

        await Expect(feld).ToHaveValueAsync("14");
    }

    [Fact]
    public async Task Regler_SchnelleSchritte_SpringtNichtZurueck()
    {
        var mannschaften = new MannschaftenSeite(Seite);
        await mannschaften.OeffnenAsync();
        await mannschaften.Neu.ClickAsync();
        var feld = mannschaften.Feld("Offensiv");

        _verbindung.VerzoegerungMs = LangsameVerbindung.LANGSAM_MS;
        await feld.FocusAsync();
        await Seite.Keyboard.PressAsync("Home");
        for (var i = 0; i < 30; i++)
        {
            await Seite.Keyboard.PressAsync("ArrowRight", new KeyboardPressOptions { Delay = TASTENABSTAND_MS });
        }
        await _verbindung.AbwartenAsync();

        await Expect(feld).ToHaveValueAsync("31");
        await Expect(mannschaften.Feld("Offensiv.Wert")).ToHaveTextAsync("31");
    }

    [Fact]
    public async Task Punktefeld_DerRangliste_BehaeltDasGetippte()
    {
        var ranglisten = new RanglistenSeite(Seite);
        await ranglisten.OeffnenAsync();
        var name = RanglistenSeite.EindeutigerName();
        await ranglisten.AnlegenAsync(name, "Argentinien");
        var feld = ranglisten.Punkte("Argentinien");

        await TippenAsync(feld, "1234567");

        await Expect(feld).ToHaveValueAsync("1234567");
        _verbindung.VerzoegerungMs = 0;
        await ranglisten.SpeichernAsync();
        (await GespeichertAsync("""
            SELECT e."Punkte"::int::text FROM "RanglistenEintraege" e
            JOIN "Ranglisten" r ON r."Id" = e."RanglisteId" WHERE r."Name" = @name
            """, name)).Should().Be("1234567");
    }

    private async Task TippenAsync(ILocator feld, string text)
    {
        _verbindung.VerzoegerungMs = LangsameVerbindung.LANGSAM_MS;
        await feld.FocusAsync();
        await Seite.Keyboard.PressAsync("Control+a");
        await Seite.Keyboard.TypeAsync(text, new KeyboardTypeOptions { Delay = TASTENABSTAND_MS });
        await _verbindung.AbwartenAsync();
    }

    /// <summary>Füllt das letzte Pflichtfeld und speichert: Was danach gespeichert ist, hatte das ViewModel.</summary>
    private async Task SpeichernOhneVerzoegerungAsync(ILocator pflichtfeld, string wert, ILocator speichern)
    {
        _verbindung.VerzoegerungMs = 0;
        await pflichtfeld.FillAsync(wert);
        await speichern.ClickAsync();
    }

    private async Task<string> GespeichertAsync(string abfrage, string name) =>
        (await server.Datenbank.SpalteLesenAsync(abfrage, ("name", name))).Single();

    private async Task<RegelwerkeSeite> NeuesRegelwerkAsync()
    {
        var regelwerke = new RegelwerkeSeite(Seite);
        await regelwerke.OeffnenAsync();
        await regelwerke.Neu.ClickAsync();
        return regelwerke;
    }

    private async Task<SpielplanSeite> ErstesGruppenspielAsync()
    {
        var turnier = await new TurniereSeite(Seite).GruppenturnierAnlegenAsync();
        var auslosung = new AuslosungSeite(Seite);
        await auslosung.OeffnenAsync();
        await auslosung.TurnierWaehlenAsync(turnier);
        await auslosung.RundeAuslosenAsync(TurniereSeite.GRUPPENPHASE, null, "Nach Töpfen");
        var spielplan = new SpielplanSeite(Seite);
        await spielplan.OeffnenAsync();
        await spielplan.RundeWaehlenAsync(TurniereSeite.GRUPPENPHASE);
        await spielplan.Zeilen.First.ClickAsync();
        await Expect(spielplan.Feld("HeimTore")).ToBeVisibleAsync();
        return spielplan;
    }
}
