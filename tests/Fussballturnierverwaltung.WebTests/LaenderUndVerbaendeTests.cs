using FluentAssertions;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Fussballturnierverwaltung.WebTests;

/// <summary>Länder und Verbände im Browser (#797, K1): die neun Abläufe der FlaUI-Klasse <c>LaenderUndVerbaendeTests</c>
/// (anlegen, bearbeiten, Prüfung beim Speichern, Löschen mit Rückfrage, je Reiter), jeweils mit Prüfung der Datenbank.
/// Jeder Test legt seine Daten unter eindeutigen Namen selbst an; der Seed bleibt unverändert. Welche Eingaben Speichern
/// sperren, prüfen auch <c>LaenderUndVerbaendeViewModelTests</c> und <c>LaenderUndVerbaendeSeiteTests</c>.</summary>
public sealed class LaenderUndVerbaendeTests(WebServer server, ChromiumBrowser browser) : IAsyncLifetime
{
    private BrowserSitzung _sitzung = null!;
    private LaenderUndVerbaendeSeite _seite = null!;

    private IPage Seite => _sitzung.Seite;

    public async ValueTask InitializeAsync()
    {
        _sitzung = await BrowserSitzung.OeffnenAsync(server, browser);
        _seite = new LaenderUndVerbaendeSeite(_sitzung.Seite);
        await _seite.OeffnenAsync();
    }

    public ValueTask DisposeAsync() => _sitzung.DisposeAsync();

    // ── Verbände ───────────────────────────────────────────

    [Fact]
    public async Task Verband_Anlegen_ErscheintMitSeinemKuerzel()
    {
        var name = LaenderUndVerbaendeSeite.EindeutigerName();
        var kuerzel = LaenderUndVerbaendeSeite.Kuerzel();

        await _seite.VerbandAnlegenAsync(name, kuerzel);

        await Expect(_seite.Zeile("Verbaende", name).GetByTestId("Verbaende.ListeKurzname")).ToHaveTextAsync(kuerzel);
        (await VerbandKuerzelAsync(name)).Should().Be(kuerzel, "gespeichert heißt: in der Datenbank");
    }

    [Fact]
    public async Task Verband_Bearbeiten_UebernimmtDieAenderungen()
    {
        var name = LaenderUndVerbaendeSeite.EindeutigerName();
        await _seite.VerbandAnlegenAsync(name, LaenderUndVerbaendeSeite.Kuerzel());
        var neuesKuerzel = LaenderUndVerbaendeSeite.Kuerzel();

        await _seite.Eintrag("Verbaende", name).ClickAsync();
        await _seite.Feld("Verbaende.Kurzname").FillAsync(neuesKuerzel);
        await _seite.Speichern.ClickAsync();

        await Expect(_seite.Zeile("Verbaende", name).GetByTestId("Verbaende.ListeKurzname")).ToHaveTextAsync(neuesKuerzel);
        (await VerbandKuerzelAsync(name)).Should().Be(neuesKuerzel);
    }

    /// <summary>Vereinsrangliste des Verbands (#574, #662 K9): Die Zuordnung bleibt nach Speichern und erneutem Öffnen
    /// stehen; ohne Wahl zeigt das Feld „keine“.</summary>
    [Fact]
    public async Task Verband_Vereinsrangliste_WirdGespeichert()
    {
        var name = LaenderUndVerbaendeSeite.EindeutigerName();
        await _seite.VerbandAnlegenAsync(name, LaenderUndVerbaendeSeite.Kuerzel());
        await _seite.Eintrag("Verbaende", name).ClickAsync();
        var feld = _seite.Feld("Verbaende.VereinsRangliste");
        var optionen = await feld.Locator("option").AllInnerTextsAsync();
        var rangliste = optionen.First(t => t.Contains("Ligapyramide Deutschland 2025/26"));

        await feld.SelectOptionAsync(new SelectOptionValue { Label = rangliste });
        await _seite.Speichern.ClickAsync();
        (await server.Datenbank.WertLesenAsync<long>(
            "SELECT COUNT(*) FROM \"Verbaende\" WHERE \"Name\" = @name AND \"VereinsRanglisteId\" IS NOT NULL", ("name", name)))
            .Should().Be(1);

        await Seite.ReloadAsync();
        await _seite.OeffnenAsync();
        await _seite.VerbaendeReiterAsync();
        await _seite.Eintrag("Verbaende", name).ClickAsync();
        await Expect(_seite.Feld("Verbaende.VereinsRangliste").Locator("option:checked")).ToHaveTextAsync(rangliste);
    }

    /// <summary>Live-Prüfung (#602): der leere Name ist am Feld markiert und sperrt Speichern.</summary>
    [Fact]
    public async Task Verband_OhneNamen_SperrtSpeichernUndMarkiertDenNamen()
    {
        await _seite.VerbaendeReiterAsync();
        await _seite.Neu.ClickAsync();
        await _seite.Feld("Verbaende.Kurzname").FillAsync(LaenderUndVerbaendeSeite.Kuerzel());

        var name = _seite.Feld("Verbaende.Name");
        await Expect(name).ToHaveAttributeAsync("aria-invalid", "true");
        var fehlerId = await name.GetAttributeAsync("aria-describedby");
        await Expect(Seite.Locator($"#{fehlerId}")).ToHaveTextAsync("Verbandsname darf nicht leer sein.");
        await Expect(_seite.Feld("Verbaende.Kurzname")).Not.ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(_seite.Speichern).ToBeDisabledAsync();
    }

    [Fact]
    public async Task Verband_Loeschen_FragtNachUndEntferntErstNachBestaetigung()
    {
        var name = LaenderUndVerbaendeSeite.EindeutigerName();
        await _seite.VerbandAnlegenAsync(name, LaenderUndVerbaendeSeite.Kuerzel());

        await _seite.Eintrag("Verbaende", name).ClickAsync();
        await _seite.LoeschenMitRueckfrageAsync(bestaetigen: false);
        await Expect(_seite.Eintrag("Verbaende", name)).ToBeVisibleAsync();
        (await VerbandAnzahlAsync(name)).Should().Be(1, "Abbrechen lässt den Verband stehen");

        await _seite.LoeschenMitRueckfrageAsync(bestaetigen: true);
        await Expect(_seite.Eintrag("Verbaende", name)).ToHaveCountAsync(0);
        (await VerbandAnzahlAsync(name)).Should().Be(0, "gelöscht heißt: nicht mehr in der Datenbank");
    }

    /// <summary>#559: Ein Verband mit Ländern lässt sich nicht löschen – die Meldung nennt den Grund ohne Rückfrage, und
    /// die Seite speichert danach weiter. Ohne das Land geht das Löschen.</summary>
    [Fact]
    public async Task Verband_MitLand_LoeschenNenntDenGrundUndSeiteSpeichertWeiter()
    {
        var verband = LaenderUndVerbaendeSeite.EindeutigerName();
        await _seite.VerbandAnlegenAsync(verband, LaenderUndVerbaendeSeite.Kuerzel());
        var land = LaenderUndVerbaendeSeite.EindeutigerName();
        await _seite.LandAnlegenAsync(land, LaenderUndVerbaendeSeite.FifaCode(), verband);

        await _seite.VerbaendeReiterAsync();
        await _seite.Eintrag("Verbaende", verband).ClickAsync();
        await _seite.Loeschen.ClickAsync();
        await Expect(_seite.Feld("Verbaende.Fehlermeldung"))
            .ToHaveTextAsync($"Der Verband „{verband}“ kann nicht gelöscht werden. Noch zugeordnet: 1 Land.");
        await Expect(Seite.GetByTestId("Dialog")).ToHaveCountAsync(0);

        var neuesKuerzel = LaenderUndVerbaendeSeite.Kuerzel();
        await _seite.Feld("Verbaende.Kurzname").FillAsync(neuesKuerzel);
        await _seite.Speichern.ClickAsync();
        await Expect(_seite.Zeile("Verbaende", verband).GetByTestId("Verbaende.ListeKurzname")).ToHaveTextAsync(neuesKuerzel);

        await _seite.LaenderReiterAsync();
        await _seite.Eintrag("Laender", land).ClickAsync();
        await _seite.LoeschenMitRueckfrageAsync(bestaetigen: true);
        await Expect(_seite.Eintrag("Laender", land)).ToHaveCountAsync(0);

        await _seite.VerbaendeReiterAsync();
        await _seite.Eintrag("Verbaende", verband).ClickAsync();
        await _seite.LoeschenMitRueckfrageAsync(bestaetigen: true);
        await Expect(_seite.Eintrag("Verbaende", verband)).ToHaveCountAsync(0);
        (await VerbandAnzahlAsync(verband)).Should().Be(0, "ohne Land ist der Verband löschbar");
    }

    // ── Länder ─────────────────────────────────────────────

    [Fact]
    public async Task Land_Anlegen_GehoertZumGewaehltenVerband()
    {
        var verband = LaenderUndVerbaendeSeite.EindeutigerName();
        var kuerzel = LaenderUndVerbaendeSeite.Kuerzel();
        await _seite.VerbandAnlegenAsync(verband, kuerzel);
        var name = LaenderUndVerbaendeSeite.EindeutigerName();
        var fifaCode = LaenderUndVerbaendeSeite.FifaCode();

        await _seite.LandAnlegenAsync(name, fifaCode, verband);

        var zeile = _seite.Zeile("Laender", name);
        await Expect(zeile.GetByTestId("Laender.ListeFifaCode")).ToHaveTextAsync(fifaCode);
        await Expect(zeile.GetByTestId("Laender.ListeVerband")).ToHaveTextAsync(kuerzel);
        (await server.Datenbank.WertLesenAsync<string>(
            "SELECT v.\"Name\" FROM \"Laender\" l JOIN \"Verbaende\" v ON v.\"Id\" = l.\"VerbandId\" WHERE l.\"Name\" = @name",
            ("name", name))).Should().Be(verband);
    }

    /// <summary>Der geleerte FIFA-Code ist am Feld markiert (#602), mit dem neuen Code wird gespeichert.</summary>
    [Fact]
    public async Task Land_Bearbeiten_UebernimmtDieAenderungen()
    {
        var verband = LaenderUndVerbaendeSeite.EindeutigerName();
        await _seite.VerbandAnlegenAsync(verband, LaenderUndVerbaendeSeite.Kuerzel());
        var name = LaenderUndVerbaendeSeite.EindeutigerName();
        await _seite.LandAnlegenAsync(name, LaenderUndVerbaendeSeite.FifaCode(), verband);
        var neuerCode = LaenderUndVerbaendeSeite.FifaCode();

        await _seite.Eintrag("Laender", name).ClickAsync();
        var feld = _seite.Feld("Laender.FifaCode");
        await feld.FillAsync("");
        await Expect(feld).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(Seite.Locator($"#{await feld.GetAttributeAsync("aria-describedby")}"))
            .ToHaveTextAsync("FIFA-Code darf nicht leer sein.");
        await feld.FillAsync(neuerCode);
        await _seite.Speichern.ClickAsync();

        await Expect(_seite.Zeile("Laender", name).GetByTestId("Laender.ListeFifaCode")).ToHaveTextAsync(neuerCode);
        (await server.Datenbank.WertLesenAsync<string>("SELECT \"FifaCode\" FROM \"Laender\" WHERE \"Name\" = @name", ("name", name)))
            .Should().Be(neuerCode);
    }

    [Fact]
    public async Task Land_Loeschen_FragtNachUndEntferntErstNachBestaetigung()
    {
        var verband = LaenderUndVerbaendeSeite.EindeutigerName();
        await _seite.VerbandAnlegenAsync(verband, LaenderUndVerbaendeSeite.Kuerzel());
        var name = LaenderUndVerbaendeSeite.EindeutigerName();
        await _seite.LandAnlegenAsync(name, LaenderUndVerbaendeSeite.FifaCode(), verband);

        await _seite.Eintrag("Laender", name).ClickAsync();
        await _seite.LoeschenMitRueckfrageAsync(bestaetigen: false);
        await Expect(_seite.Eintrag("Laender", name)).ToBeVisibleAsync();
        (await LandAnzahlAsync(name)).Should().Be(1, "Abbrechen lässt das Land stehen");

        await _seite.LoeschenMitRueckfrageAsync(bestaetigen: true);
        await Expect(_seite.Eintrag("Laender", name)).ToHaveCountAsync(0);
        (await LandAnzahlAsync(name)).Should().Be(0, "gelöscht heißt: nicht mehr in der Datenbank");
    }

    // ── Datenbank ──────────────────────────────────────────

    private Task<string> VerbandKuerzelAsync(string name) =>
        server.Datenbank.WertLesenAsync<string>("SELECT \"Kurzname\" FROM \"Verbaende\" WHERE \"Name\" = @name", ("name", name));

    private Task<long> VerbandAnzahlAsync(string name) =>
        server.Datenbank.WertLesenAsync<long>("SELECT COUNT(*) FROM \"Verbaende\" WHERE \"Name\" = @name", ("name", name));

    private Task<long> LandAnzahlAsync(string name) =>
        server.Datenbank.WertLesenAsync<long>("SELECT COUNT(*) FROM \"Laender\" WHERE \"Name\" = @name", ("name", name));
}
