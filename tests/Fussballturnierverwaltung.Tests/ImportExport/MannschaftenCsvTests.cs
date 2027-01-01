using FluentAssertions;
using Fussballturnierverwaltung.Application.ImportExport;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Stammdaten.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Tests.Simulation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.ImportExport;

/// <summary>CSV-Export und -Import der Mannschaften behalten die Spielweise (#667, nachgetragen): Export und Reimport
/// stellen sie wieder her, eine Datei ohne diese Spalten (ältere Exporte) lässt sie bei vorhandenen Mannschaften
/// unverändert.</summary>
public sealed class MannschaftenCsvTests : IDisposable
{
    private readonly MemoryStream _datei = new();
    private readonly TurnierverwaltungDbContext _ctx = SimulationsDienste.NeuerContext();

    public void Dispose()
    {
        _datei.Dispose();
        _ctx.Dispose();
    }

    private MannschaftenCsvService Service()
    {
        var mannschaftRepo = new MannschaftRepository(_ctx);
        return new MannschaftenCsvService(
            mannschaftRepo, new LandRepository(_ctx),
            new MannschaftService(mannschaftRepo, new MannschaftValidator(), new HostBenutzer(), NullLogger<MannschaftService>.Instance),
            new ImportValidator(), new HostBenutzer(), NullLogger<MannschaftenCsvService>.Instance);
    }

    private async Task<ImportErgebnis> Importieren()
    {
        _datei.Position = 0;
        return await Service().MannschaftenImportierenAsync(_datei);
    }

    private Mannschaft TeamAnlegen(Grundausrichtung grundausrichtung, Flexibilitaet flexibilitaet)
    {
        var verband = new Verband { Name = "Testverband", Kurzname = "TV" };
        var land = new Land { Name = "Testland", Kurzname = "TL", FifaCode = "TST", Verband = verband };
        var team = new Mannschaft
        {
            Name = "Testelf", Kurzname = "TE", Land = land,
            OffensivRating = 80, MittelfeldRating = 78, DefensivRating = 76, Heimstaerke = 75, Auswaertsstaerke = 65,
            Grundausrichtung = grundausrichtung, Flexibilitaet = flexibilitaet
        };
        _ctx.Mannschaften.Add(team);
        _ctx.SaveChanges();
        return team;
    }

    private async Task<Mannschaft> Neugeladen(int id)
    {
        _ctx.ChangeTracker.Clear();
        return await _ctx.Mannschaften.SingleAsync(m => m.Id == id);
    }

    [Fact]
    public async Task ExportUndReimport_StelltDieSpielweiseWiederHer()
    {
        var team = TeamAnlegen(Grundausrichtung.SehrOffensiv, Flexibilitaet.Starr);
        await Service().MannschaftenExportierenCsvAsync(_datei);
        team.Grundausrichtung = Grundausrichtung.Defensiv;
        team.Flexibilitaet = Flexibilitaet.Flexibel;
        _ctx.SaveChanges();

        var ergebnis = await Importieren();

        ergebnis.Aktualisiert.Should().Be(1);
        var neu = await Neugeladen(team.Id);
        (neu.Grundausrichtung, neu.Flexibilitaet).Should().Be((Grundausrichtung.SehrOffensiv, Flexibilitaet.Starr));
    }

    /// <summary>#843 K10: Die Meldungen je Zeile stehen auch im Browser.</summary>
    [Fact]
    public async Task Import_TechnischerFehlerJeZeile_NenntKeinenAusnahmetext()
    {
        TeamAnlegen(Grundausrichtung.Ausgeglichen, Flexibilitaet.Normal);
        await Service().MannschaftenExportierenCsvAsync(_datei);
        var ausfallend = AusfallendeAbfrage.Als<IMannschaftRepository>();
        var service = new MannschaftenCsvService(
            ausfallend, new LandRepository(_ctx),
            new MannschaftService(ausfallend, new MannschaftValidator(), new HostBenutzer(), NullLogger<MannschaftService>.Instance),
            new ImportValidator(), new HostBenutzer(), NullLogger<MannschaftenCsvService>.Instance);
        _datei.Position = 0;

        var ergebnis = await service.MannschaftenImportierenAsync(_datei);

        ergebnis.FehlerMeldungen.Should().Equal($"Zeile 2: {Nutzermeldung.UNERWARTET}");
    }

    /// <summary>Rundlauf wie im GUI-Test <c>ImportExportTests</c> (#776): Eine Mannschaft wird exportiert, gelöscht und aus
    /// der Datei wieder importiert — nur sie ist neu, die übrigen bleiben unverändert, und sie steht mit denselben
    /// Werten wieder in der Datenbank.</summary>
    [Fact]
    public async Task ExportLoeschenReimport_StelltDieGeloeschteMannschaftMitDenselbenWertenWiederHer()
    {
        var team = TeamAnlegen(Grundausrichtung.SehrOffensiv, Flexibilitaet.Starr);
        var land = team.Land;
        _ctx.Mannschaften.Add(new Mannschaft { Name = "Bleibt", Kurzname = "BL", Land = land, OffensivRating = 50, MittelfeldRating = 50, DefensivRating = 50, Heimstaerke = 100, Auswaertsstaerke = 100 });
        _ctx.SaveChanges();
        var vorher = (team.Name, team.Kurzname, team.LandId, team.OffensivRating, team.MittelfeldRating, team.DefensivRating,
            team.Heimstaerke, team.Auswaertsstaerke);
        await Service().MannschaftenExportierenCsvAsync(_datei);
        Datenstrom.Text(_datei).Should().Contain(team.Name, "die Datei enthält die Mannschaft");
        _ctx.Mannschaften.Remove(team);
        _ctx.SaveChanges();
        (await _ctx.Mannschaften.AnyAsync(m => m.Name == "Testelf")).Should().BeFalse();

        var ergebnis = await Importieren();

        (ergebnis.Neu, ergebnis.Fehler).Should().Be((1, 0), "nur die gelöschte Mannschaft fehlte: " + string.Join("; ", ergebnis.FehlerMeldungen));
        ergebnis.Aktualisiert.Should().Be(1, "die vorhandene wird mit ihren eigenen Werten überschrieben");
        _ctx.ChangeTracker.Clear();
        var neu = await _ctx.Mannschaften.SingleAsync(m => m.Name == "Testelf");
        (neu.Name, neu.Kurzname, neu.LandId, neu.OffensivRating, neu.MittelfeldRating, neu.DefensivRating,
            neu.Heimstaerke, neu.Auswaertsstaerke).Should().Be(vorher);
        (await _ctx.Mannschaften.CountAsync()).Should().Be(2);
    }

    // ── Formelzeichen (#865, K2) ──────────────────────────────────────────

    [Theory]
    [InlineData("=1+1")]
    [InlineData("+Elf")]
    [InlineData("-Elf; \"die\" Zweite")]
    [InlineData("@Elf")]
    public async Task NameMitFormelzeichen_WirdAlsTextExportiertUndUnveraendertImportiert(string name)
    {
        var team = TeamAnlegen(Grundausrichtung.Ausgeglichen, Flexibilitaet.Normal);
        team.Name = name;
        _ctx.SaveChanges();
        await Service().MannschaftenExportierenCsvAsync(_datei);
        Datenstrom.Text(_datei).ReplaceLineEndings("\n").Split('\n')[1].Should().StartWith("\"\t" + name[0]);

        var ergebnis = await Importieren();

        (ergebnis.Neu, ergebnis.Aktualisiert, ergebnis.Fehler).Should().Be((0, 1, 0));
        (await Neugeladen(team.Id)).Name.Should().Be(name);
    }

    // ── Kondition (#677, K9) ──────────────────────────────────────────────

    [Fact]
    public async Task ExportUndReimport_StelltDieKonditionWiederHer_UndExportHatDieSpalte()
    {
        var team = TeamAnlegen(Grundausrichtung.Ausgeglichen, Flexibilitaet.Normal);
        team.Kondition = Kondition.Stark;
        _ctx.SaveChanges();
        await Service().MannschaftenExportierenCsvAsync(_datei);
        Datenstrom.Text(_datei).ReplaceLineEndings("\n").Split('\n')[0].Should().EndWith(";Kondition;Nervenstaerke");
        team.Kondition = Kondition.Schwach;
        _ctx.SaveChanges();

        await Importieren();

        (await Neugeladen(team.Id)).Kondition.Should().Be(Kondition.Stark);
    }

    [Fact]
    public async Task ImportOhneKonditionSpalte_LaesstBestehendeUnveraendert_NeueBekommenNormal()
    {
        var team = TeamAnlegen(Grundausrichtung.Ausgeglichen, Flexibilitaet.Normal);
        team.Kondition = Kondition.Schwach;
        _ctx.SaveChanges();
        Datenstrom.Zeilen(_datei, [
            "Name;Kurzname;Mannschaftsart;LandFifaCode;OffensivRating;MittelfeldRating;DefensivRating;Heimstaerke;Auswaertsstaerke",
            "Testelf;TE;Verein;TST;81;78;76;75;65",
            "Neuelf;NE;Verein;TST;70;70;70;75;65"
        ]);

        await Importieren();

        (await Neugeladen(team.Id)).Kondition.Should().Be(Kondition.Schwach);
        _ctx.ChangeTracker.Clear();
        (await _ctx.Mannschaften.SingleAsync(m => m.Name == "Neuelf")).Kondition.Should().Be(Kondition.Normal);
    }

    // ── Nervenstärke (#669, K7) ───────────────────────────────────────────

    [Fact]
    public async Task ExportUndReimport_StelltDieNervenstaerkeWiederHer_UndExportHatDieSpalte()
    {
        var team = TeamAnlegen(Grundausrichtung.Ausgeglichen, Flexibilitaet.Normal);
        team.Nervenstaerke = Nervenstaerke.Stark;
        _ctx.SaveChanges();
        await Service().MannschaftenExportierenCsvAsync(_datei);
        Datenstrom.Text(_datei).ReplaceLineEndings("\n").Split('\n')[0].Should().EndWith(";Nervenstaerke");
        team.Nervenstaerke = Nervenstaerke.Schwach;
        _ctx.SaveChanges();

        await Importieren();

        (await Neugeladen(team.Id)).Nervenstaerke.Should().Be(Nervenstaerke.Stark);
    }

    [Fact]
    public async Task ImportOhneNervenstaerkeSpalte_LaesstBestehendeUnveraendert_NeueBekommenNormal()
    {
        var team = TeamAnlegen(Grundausrichtung.Ausgeglichen, Flexibilitaet.Normal);
        team.Nervenstaerke = Nervenstaerke.Schwach;
        _ctx.SaveChanges();
        Datenstrom.Zeilen(_datei, [
            "Name;Kurzname;Mannschaftsart;LandFifaCode;OffensivRating;MittelfeldRating;DefensivRating;Heimstaerke;Auswaertsstaerke",
            "Testelf;TE;Verein;TST;81;78;76;75;65",
            "Neuelf;NE;Verein;TST;70;70;70;75;65"
        ]);

        await Importieren();

        (await Neugeladen(team.Id)).Nervenstaerke.Should().Be(Nervenstaerke.Schwach);
        _ctx.ChangeTracker.Clear();
        (await _ctx.Mannschaften.SingleAsync(m => m.Name == "Neuelf")).Nervenstaerke.Should().Be(Nervenstaerke.Normal);
    }

    [Fact]
    public async Task ImportOhneSpielweiseSpalten_LaesstSieUnveraendert()
    {
        var team = TeamAnlegen(Grundausrichtung.Defensiv, Flexibilitaet.Flexibel);
        Datenstrom.Zeilen(_datei, [
            "Name;Kurzname;Mannschaftsart;LandFifaCode;OffensivRating;MittelfeldRating;DefensivRating;Heimstaerke;Auswaertsstaerke",
            "Testelf;TE;Verein;TST;81;78;76;75;65"
        ]);

        await Importieren();

        var neu = await Neugeladen(team.Id);
        neu.OffensivRating.Should().Be(81, "der Import hat die Mannschaft aktualisiert");
        (neu.Grundausrichtung, neu.Flexibilitaet).Should().Be((Grundausrichtung.Defensiv, Flexibilitaet.Flexibel));
    }

    // ── Wappen (#681) ─────────────────────────────────────────────────────

    private static readonly byte[] _wappen = [1, 2, 3, 4];

    [Fact]
    public async Task ImportAktualisiertVorhandene_LaesstIhrWappenUnveraendert()
    {
        var team = TeamAnlegen(Grundausrichtung.Ausgeglichen, Flexibilitaet.Normal);
        team.Wappen = _wappen;
        _ctx.SaveChanges();
        Datenstrom.Zeilen(_datei, [
            "Name;Kurzname;Mannschaftsart;LandFifaCode;OffensivRating;MittelfeldRating;DefensivRating;Heimstaerke;Auswaertsstaerke",
            "Testelf;TE;Verein;TST;81;78;76;75;65"
        ]);

        await Importieren();

        var neu = await Neugeladen(team.Id);
        neu.OffensivRating.Should().Be(81, "der Import hat die Mannschaft aktualisiert");
        neu.Wappen.Should().Equal(_wappen);
    }

    /// <summary>Die Mannschaftspflege übergibt <c>null</c> als „Wappen entfernen“ – das darf nie zu „unverändert“ werden.</summary>
    [Fact]
    public async Task AktualisierenOhneWappen_EntferntDasWappen()
    {
        var team = TeamAnlegen(Grundausrichtung.Ausgeglichen, Flexibilitaet.Normal);
        team.Wappen = _wappen;
        _ctx.SaveChanges();
        var mannschaftRepo = new MannschaftRepository(_ctx);
        var service = new MannschaftService(mannschaftRepo, new MannschaftValidator(), new HostBenutzer(), NullLogger<MannschaftService>.Instance);

        await service.AktualisierenAsync(team.Id, new MannschaftAktualisierenEingabe(
            "Testelf", "TE", team.LandId, 80, 78, 76, 75, 65, Wappen: null));

        (await Neugeladen(team.Id)).Wappen.Should().BeNull();
    }
}
