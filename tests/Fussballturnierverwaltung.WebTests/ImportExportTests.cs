using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Import und Export im Browser (#807, K6, K7): Hoch- und Herunterladen mit Prüfung der Datenbank. Den Inhalt
/// der Dateien Zeichen für Zeichen prüft <c>ImportExportAusgabeTests</c>, die Zustände <c>ImportExportSeiteTests</c>.</summary>
public sealed class ImportExportTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private BrowserSitzung _sitzung = null!;
    private ImportExportSeite _seite = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _seite = new ImportExportSeite(Seite);
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    [Fact]
    public async Task Mannschaften_Herunterladen_Aendern_Hochladen_SchreibtInDieDatenbank()
    {
        var name = MannschaftenSeite.EindeutigerName();
        var mannschaften = new MannschaftenSeite(Seite);
        await mannschaften.OeffnenAsync();
        await mannschaften.AnlegenAsync(name, "WIE", 70);

        await _seite.OeffnenAsync();
        var (dateiname, inhalt) = await _seite.HerunterladenAsync("MannschaftenExportieren");

        dateiname.Should().Be("Mannschaften.csv");
        await Expect(_seite.Status).ToContainTextAsync("Mannschaft(en) exportiert → Mannschaften.csv");
        inhalt.Should().StartWith(new byte[] { 0xEF, 0xBB, 0xBF });
        var zeilen = Zeilen(inhalt);
        var zeile = zeilen.Single(z => z.StartsWith(name + ";", StringComparison.Ordinal)).Split(';');
        zeile[4] = "55"; // OffensivRating

        await _seite.HochladenAsync(zeilen[0] + "\n" + string.Join(';', zeile));

        await Expect(_seite.Status).ToHaveTextAsync("Mannschaft(en) importiert: 1 aktualisiert.");
        await Expect(_seite.Fehlermeldung).ToHaveCountAsync(0);
        (await Offensiv(name)).Should().Be(55);
    }

    [Fact]
    public async Task Import_MitFehlerhafterZeile_NenntZeileUndImportiertDenRest()
    {
        var name = MannschaftenSeite.EindeutigerName();
        var code = await server.Datenbank.WertLesenAsync<string>("SELECT \"FifaCode\" FROM \"Laender\" ORDER BY \"Id\" LIMIT 1");
        await _seite.OeffnenAsync();

        await _seite.HochladenAsync(
            "Name;Kurzname;LandFifaCode;OffensivRating;MittelfeldRating;DefensivRating\n" +
            $"{name};WIF;{code};66;67;68\n" +
            $";WIX;{code};66;67;68\n");

        await Expect(_seite.Fehlermeldung).ToHaveTextAsync("1 Zeile(n) mit Fehlern.");
        await Expect(_seite.ImportDetail).ToContainTextAsync("Zeile 3:");
        await Expect(_seite.Status).ToHaveTextAsync("Mannschaft(en) importiert: 1 neu.");
        (await Offensiv(name)).Should().Be(66);
    }

    [Fact]
    public async Task Dateiauswahl_Escape_GiltAlsAbbruch()
    {
        await _seite.OeffnenAsync();

        await _seite.Feld("MannschaftenImportieren").ClickAsync();
        await Expect(Seite.GetByTestId("CsvAuswahl.Datei")).ToBeVisibleAsync();
        await Seite.Keyboard.PressAsync("Escape");

        await Expect(Seite.GetByTestId("CsvAuswahl")).ToHaveCountAsync(0);
        await Expect(_seite.Status).ToHaveCountAsync(0);
        await Expect(_seite.Fehlermeldung).ToHaveCountAsync(0);
        await Expect(_seite.Feld("MannschaftenImportieren")).ToBeEnabledAsync();
    }

    /// <summary>Spielplan und Turnierdaten eines ausgelosten Turniers. Umlaut und „/“ im Namen kommen direkt in die
    /// Datenbank, bevor die Seite die Turniere lädt.</summary>
    [Fact]
    public async Task Turnier_SpielplanUndJson_Herunterladen_PassenZurDatenbank()
    {
        var turniere = new TurniereSeite(Seite);
        var angelegt = await turniere.GruppenturnierAnlegenAsync();
        var auslosung = new AuslosungSeite(Seite);
        await auslosung.OeffnenAsync();
        await auslosung.TurnierWaehlenAsync(angelegt);
        await auslosung.RundeAuslosenAsync(TurniereSeite.GRUPPENPHASE, art: "Nach Töpfen");
        var name = $"Über/Pokal {angelegt[^8..]}";
        await server.Datenbank.AusfuehrenAsync(
            "UPDATE \"TurnierInstanzen\" SET \"Name\" = @neu WHERE \"Name\" = @alt", ("neu", name), ("alt", angelegt));
        var spiele = await server.Datenbank.WertLesenAsync<long>(
            "SELECT COUNT(*) FROM \"Spiele\" s JOIN \"TurnierInstanzen\" t ON t.\"Id\" = s.\"TurnierInstanzId\" WHERE t.\"Name\" = @name",
            ("name", name));
        spiele.Should().BePositive();

        await _seite.OeffnenAsync();
        await _seite.TurnierWaehlenAsync(name);
        var (csvName, csv) = await _seite.HerunterladenAsync("SpielplanExportieren");

        var dateistamm = $"Über_Pokal {angelegt[^8..]}_2027";
        csvName.Should().Be($"Spielplan_{dateistamm}.csv");
        await Expect(_seite.Status).ToHaveTextAsync($"{spiele} Spiel(e) exportiert → {csvName}");
        Zeilen(csv).Skip(1).Should().HaveCount((int)spiele).And.OnlyContain(z => z.StartsWith(name + ";", StringComparison.Ordinal));

        var (jsonName, json) = await _seite.HerunterladenAsync("TurnierJsonExportieren");

        jsonName.Should().Be($"Turnier_{dateistamm}.json");
        await Expect(_seite.Status).ToHaveTextAsync($"Turnierdaten exportiert → {jsonName}");
        using var dokument = JsonDocument.Parse(Encoding.UTF8.GetString(json).TrimStart('\uFEFF'));
        dokument.RootElement.GetProperty("turnier").GetString().Should().Be(name);
        dokument.RootElement.GetProperty("runden")[0].GetProperty("anzahlSpiele").GetInt64().Should().Be(spiele);
    }

    private static string[] Zeilen(byte[] inhalt) =>
        Encoding.UTF8.GetString(inhalt).TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private Task<int> Offensiv(string name) =>
        server.Datenbank.WertLesenAsync<int>("SELECT \"OffensivRating\" FROM \"Mannschaften\" WHERE \"Name\" = @name", ("name", name));
}
