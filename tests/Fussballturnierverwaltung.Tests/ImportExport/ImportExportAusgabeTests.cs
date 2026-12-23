using FluentAssertions;
using Fussballturnierverwaltung.Application.ImportExport;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Tests.Simulation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.ImportExport;

/// <summary>Sichert die vollständige Ausgabe von Mannschaften-CSV, Spielplan-CSV und Turnier-JSON sowie das Verhalten des
/// Mannschaften-Imports Zeichen für Zeichen ab (#510, K1–K3), bevor der <c>MannschaftenCsvService</c> zerlegt wird. Die
/// erwarteten Texte stehen ausgeschrieben im Test; nur der Zeitstempel <c>exportiertAm</c> und die Zeilenenden werden
/// vor dem Vergleich vereinheitlicht.</summary>
public sealed class ImportExportAusgabeTests : IDisposable
{
    private readonly string _datei = Path.Combine(Path.GetTempPath(), $"ausgabe-{Guid.NewGuid():N}.tmp");
    private readonly TurnierverwaltungDbContext _ctx = SimulationsDienste.NeuerContext();

    public void Dispose()
    {
        File.Delete(_datei);
        _ctx.Dispose();
    }

    private MannschaftenCsvService Service()
    {
        var mannschaftRepo = new MannschaftRepository(_ctx);
        return new MannschaftenCsvService(
            mannschaftRepo, new LandRepository(_ctx),
            new MannschaftService(mannschaftRepo, new MannschaftValidator(), NullLogger<MannschaftService>.Instance),
            new ImportValidator(), NullLogger<MannschaftenCsvService>.Instance);
    }

    private TurnierExportService ExportService() =>
        new(new SpielRepository(_ctx), new TurnierInstanzRepository(_ctx), NullLogger<TurnierExportService>.Instance);

    private static string Normal(string text) => text.Replace("\r\n", "\n");

    private string Gelesen() => Normal(File.ReadAllText(_datei));

    // ── Testdaten ─────────────────────────────────────────────────────────

    private void LaenderAnlegen()
    {
        _ctx.Verbaende.Add(new Verband { Id = 1, Name = "Verband", Kurzname = "V" });
        _ctx.Laender.AddRange(
            new Land { Id = 1, Name = "Land Eins", Kurzname = "L1", FifaCode = "LAN", VerbandId = 1 },
            new Land { Id = 2, Name = "Land Zwei", Kurzname = "L2", FifaCode = "ZWE", VerbandId = 1 });
        _ctx.SaveChanges();
    }

    /// <summary>Drei Mannschaften, darunter eine mit Semikolon und eine mit Anführungszeichen im Namen.</summary>
    private void MannschaftenAnlegen()
    {
        LaenderAnlegen();
        _ctx.Mannschaften.AddRange(
            new Mannschaft
            {
                Id = 1, Name = "Alpha;Beta", Kurzname = "AB", Mannschaftsart = Mannschaftsart.Verein, LandId = 1,
                OffensivRating = 80, MittelfeldRating = 78, DefensivRating = 76, Heimstaerke = 75, Auswaertsstaerke = 65,
                Grundausrichtung = Grundausrichtung.SehrOffensiv, Flexibilitaet = Flexibilitaet.Starr,
                Kondition = Kondition.Stark, Nervenstaerke = Nervenstaerke.Schwach
            },
            new Mannschaft
            {
                Id = 2, Name = "Gamma", Kurzname = "GA", Mannschaftsart = Mannschaftsart.Verein, LandId = 2,
                OffensivRating = 60, MittelfeldRating = 61, DefensivRating = 62, Heimstaerke = 63, Auswaertsstaerke = 64,
                Grundausrichtung = Grundausrichtung.Defensiv, Flexibilitaet = Flexibilitaet.Flexibel,
                Kondition = Kondition.Schwach, Nervenstaerke = Nervenstaerke.Stark
            },
            new Mannschaft
            {
                Id = 3, Name = "Auswahl \"Delta\"", Kurzname = "DE", Mannschaftsart = Mannschaftsart.Nationalmannschaft,
                LandId = 1, OffensivRating = 90, MittelfeldRating = 91, DefensivRating = 92, Heimstaerke = 93,
                Auswaertsstaerke = 94
            });
        _ctx.SaveChanges();
    }

    /// <summary>Zwei Runden (absichtlich in umgekehrter Reihenfolge angelegt), Spiele mit Platzhalter, offenem Spiel,
    /// Verlängerung, Elfmeterschießen, Wiederholungsspiel und einem Semikolon im Mannschaftsnamen.</summary>
    private void TurnierAnlegen()
    {
        MannschaftenAnlegen();
        _ctx.TurnierInstanzen.Add(new TurnierInstanz
        {
            Id = 1, Name = "Test;Cup", SaisonOderJahr = "2026", Status = TurnierStatus.Laufend
        });
        _ctx.TurnierRunden.AddRange(
            new TurnierRunde { Id = 1, TurnierInstanzId = 1, Name = "Finale", Reihenfolge = 2, Rundenart = Rundenart.Finale },
            new TurnierRunde { Id = 2, TurnierInstanzId = 1, Name = "Vorrunde", Reihenfolge = 1, Rundenart = Rundenart.Liga });
        _ctx.Spiele.AddRange(
            // Vorrunde
            new Spiel
            {
                Id = 1, TurnierInstanzId = 1, TurnierRundeId = 2, Spielnummer = 1, Spieltag = 1,
                Datum = new DateOnly(2026, 6, 11), HeimMannschaftId = 1, AuswaertsMannschaftId = 2,
                Status = SpielStatus.Abgeschlossen
            },
            new Spiel
            {
                Id = 2, TurnierInstanzId = 1, TurnierRundeId = 2, Spielnummer = 2, Spieltag = 2,
                HeimMannschaftId = 2, AuswaertsPlatzhalterName = "Sieger A", Status = SpielStatus.Geplant
            },
            new Spiel
            {
                Id = 3, TurnierInstanzId = 1, TurnierRundeId = 2, Spielnummer = 3, Spieltag = 3,
                HeimMannschaftId = 3, AuswaertsMannschaftId = 1, Status = SpielStatus.Abgeschlossen
            },
            new Spiel
            {
                Id = 4, TurnierInstanzId = 1, TurnierRundeId = 2, Spielnummer = 4, Spieltag = 4,
                HeimMannschaftId = 2, AuswaertsMannschaftId = 3, Status = SpielStatus.Abgeschlossen
            },
            // Finale: Mannschaft fehlt und kein Platzhalter → „ID <leer>“
            new Spiel
            {
                Id = 5, TurnierInstanzId = 1, TurnierRundeId = 1, Spielnummer = 5,
                Datum = new DateOnly(2026, 7, 19), HeimMannschaftId = 1, AuswaertsMannschaftId = 2,
                Status = SpielStatus.Abgeschlossen
            },
            new Spiel
            {
                Id = 6, TurnierInstanzId = 1, TurnierRundeId = 1, Spielnummer = 6, Status = SpielStatus.Verschoben
            });
        _ctx.SpielErgebnisse.AddRange(
            new SpielErgebnis
            {
                SpielId = 1, HeimToreRegulaer = 2, AuswaertsToreRegulaer = 1, SiegerMannschaftId = 1,
                EntscheidungArt = EntscheidungArt.RegulaereSpielzeit
            },
            new SpielErgebnis
            {
                SpielId = 3, HeimToreRegulaer = 1, AuswaertsToreRegulaer = 1,
                HeimToreVerlaengerung = 1, AuswaertsToreVerlaengerung = 0, SiegerMannschaftId = 3,
                EntscheidungArt = EntscheidungArt.Verlaengerung
            },
            new SpielErgebnis
            {
                SpielId = 4, HeimToreRegulaer = 0, AuswaertsToreRegulaer = 0,
                HeimToreVerlaengerung = 0, AuswaertsToreVerlaengerung = 0,
                HeimElfmetertore = 4, AuswaertsElfmetertore = 3, SiegerMannschaftId = 2,
                EntscheidungArt = EntscheidungArt.Elfmeterschiessen
            },
            new SpielErgebnis
            {
                SpielId = 5, HeimToreRegulaer = 1, AuswaertsToreRegulaer = 1,
                HeimToreWiederholung = 2, AuswaertsToreWiederholung = 2,
                HeimToreWiederholungVerlaengerung = 1, AuswaertsToreWiederholungVerlaengerung = 0,
                SiegerMannschaftId = 1, EntscheidungArt = EntscheidungArt.Wiederholungsspiel
            });
        _ctx.SaveChanges();
    }

    // ── Ausgabe: Mannschaften-CSV (K1) ────────────────────────────────────

    [Fact]
    public async Task MannschaftenCsv_IstVollstaendigUndZeichengenau()
    {
        MannschaftenAnlegen();

        int anzahl = await Service().MannschaftenExportierenCsvAsync(_datei);

        anzahl.Should().Be(3);
        Gelesen().Should().Be(
            "Name;Kurzname;Mannschaftsart;LandFifaCode;OffensivRating;MittelfeldRating;DefensivRating;Heimstaerke;Auswaertsstaerke;Grundausrichtung;Flexibilitaet;Kondition;Nervenstaerke\n" +
            "\"Alpha;Beta\";AB;Verein;LAN;80;78;76;75;65;SehrOffensiv;Starr;Stark;Schwach\n" +
            "Gamma;GA;Verein;ZWE;60;61;62;63;64;Defensiv;Flexibel;Schwach;Stark\n" +
            "\"Auswahl \"\"Delta\"\"\";DE;Nationalmannschaft;LAN;90;91;92;93;94;Ausgeglichen;Normal;Normal;Normal\n");
    }

    [Fact]
    public async Task MannschaftenCsv_ZuLeererDatenbank_SchreibtNurDieKopfzeile()
    {
        int anzahl = await Service().MannschaftenExportierenCsvAsync(_datei);

        anzahl.Should().Be(0);
        Gelesen().Should().Be(
            "Name;Kurzname;Mannschaftsart;LandFifaCode;OffensivRating;MittelfeldRating;DefensivRating;Heimstaerke;Auswaertsstaerke;Grundausrichtung;Flexibilitaet;Kondition;Nervenstaerke\n");
    }

    [Fact]
    public async Task MannschaftenCsv_LegtFehlendesZielverzeichnisAn()
    {
        string verzeichnis = Path.Combine(Path.GetTempPath(), $"export-{Guid.NewGuid():N}", "unter");
        string ziel = Path.Combine(verzeichnis, "m.csv");
        try
        {
            await Service().MannschaftenExportierenCsvAsync(ziel);

            File.Exists(ziel).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(verzeichnis)!, recursive: true);
        }
    }

    // ── Ausgabe: Spielplan-CSV (K1) ───────────────────────────────────────

    [Fact]
    public async Task SpielplanCsv_IstVollstaendigUndZeichengenau()
    {
        TurnierAnlegen();

        int anzahl = await ExportService().SpielplanExportierenCsvAsync(1, _datei);

        anzahl.Should().Be(6);
        Gelesen().Should().Be(
            "Turnier;Saison;Runde;SpielNr;Spieltag;Heim;Auswaerts;HeimTore;AuswaertsTore;HeimToreNV;AuswaertsToreNV;HeimElf;AuswaertsElf;HeimWdh;AuswaertsWdh;HeimWdhNV;AuswaertsWdhNV;Status;Entscheidung\n" +
            "\"Test;Cup\";2026;Vorrunde;1;1;\"Alpha;Beta\";Gamma;2;1;;;;;;;;;Abgeschlossen;RegulaereSpielzeit\n" +
            "\"Test;Cup\";2026;Vorrunde;2;2;Gamma;Sieger A;;;;;;;;;;;Geplant;\n" +
            "\"Test;Cup\";2026;Vorrunde;3;3;\"Auswahl \"\"Delta\"\"\";\"Alpha;Beta\";1;1;1;0;;;;;;;Abgeschlossen;Verlaengerung\n" +
            "\"Test;Cup\";2026;Vorrunde;4;4;Gamma;\"Auswahl \"\"Delta\"\"\";0;0;0;0;4;3;;;;;Abgeschlossen;Elfmeterschiessen\n" +
            "\"Test;Cup\";2026;Finale;5;;\"Alpha;Beta\";Gamma;1;1;;;;;2;2;1;0;Abgeschlossen;Wiederholungsspiel\n" +
            "\"Test;Cup\";2026;Finale;6;;ID ;ID ;;;;;;;;;;;Verschoben;\n");
    }

    [Fact]
    public async Task SpielplanCsv_UnbekanntesTurnier_WirftOhneDatei()
    {
        Func<Task> aktion = () => ExportService().SpielplanExportierenCsvAsync(99, _datei);

        (await aktion.Should().ThrowAsync<InvalidOperationException>()).WithMessage("Turnier 99 nicht gefunden.");
        File.Exists(_datei).Should().BeFalse();
    }

    // ── Ausgabe: Turnier-JSON (K1) ────────────────────────────────────────

    [Fact]
    public async Task TurnierJson_IstVollstaendigUndZeichengenau()
    {
        TurnierAnlegen();

        await ExportService().TurnierExportierenJsonAsync(1, _datei);

        string json = string.Join('\n', Gelesen().Split('\n').Select(zeile =>
            zeile.TrimStart().StartsWith("\"exportiertAm\":", StringComparison.Ordinal)
                ? "  \"exportiertAm\": \"ZEIT\","
                : zeile));
        json.Should().Be(Normal(ErwartetesJson));
    }

    [Fact]
    public async Task TurnierJson_UnbekanntesTurnier_WirftOhneDatei()
    {
        Func<Task> aktion = () => ExportService().TurnierExportierenJsonAsync(99, _datei);

        (await aktion.Should().ThrowAsync<InvalidOperationException>()).WithMessage("Turnier 99 nicht gefunden.");
        File.Exists(_datei).Should().BeFalse();
    }

    /// <summary>Reihenfolge und Namen der Eigenschaften gehören zur Ausgabe; „exportiertAm“ ist durch ZEIT ersetzt.</summary>
    private const string ErwartetesJson = """
{
  "turnier": "Test;Cup",
  "saison": "2026",
  "status": "Laufend",
  "exportiertAm": "ZEIT",
  "runden": [
    {
      "reihenfolge": 1,
      "name": "Vorrunde",
      "rundenart": "Liga",
      "anzahlSpiele": 4,
      "abgeschlossen": 3,
      "spiele": [
        {
          "nr": 1,
          "spieltag": 1,
          "datum": "2026-06-11",
          "heim": "Alpha;Beta",
          "auswaerts": "Gamma",
          "heimTore": 2,
          "auswaertsTore": 1,
          "heimToreNV": null,
          "auswaertsToreNV": null,
          "heimElf": null,
          "auswaertsElf": null,
          "heimToreWdh": null,
          "auswaertsToreWdh": null,
          "heimToreWdhNV": null,
          "auswaertsToreWdhNV": null,
          "status": "Abgeschlossen",
          "entscheidung": "RegulaereSpielzeit",
          "sieger": "Alpha;Beta"
        },
        {
          "nr": 2,
          "spieltag": 2,
          "datum": null,
          "heim": "Gamma",
          "auswaerts": "Sieger A",
          "heimTore": null,
          "auswaertsTore": null,
          "heimToreNV": null,
          "auswaertsToreNV": null,
          "heimElf": null,
          "auswaertsElf": null,
          "heimToreWdh": null,
          "auswaertsToreWdh": null,
          "heimToreWdhNV": null,
          "auswaertsToreWdhNV": null,
          "status": "Geplant",
          "entscheidung": null,
          "sieger": null
        },
        {
          "nr": 3,
          "spieltag": 3,
          "datum": null,
          "heim": "Auswahl \"Delta\"",
          "auswaerts": "Alpha;Beta",
          "heimTore": 1,
          "auswaertsTore": 1,
          "heimToreNV": 1,
          "auswaertsToreNV": 0,
          "heimElf": null,
          "auswaertsElf": null,
          "heimToreWdh": null,
          "auswaertsToreWdh": null,
          "heimToreWdhNV": null,
          "auswaertsToreWdhNV": null,
          "status": "Abgeschlossen",
          "entscheidung": "Verlaengerung",
          "sieger": "Auswahl \"Delta\""
        },
        {
          "nr": 4,
          "spieltag": 4,
          "datum": null,
          "heim": "Gamma",
          "auswaerts": "Auswahl \"Delta\"",
          "heimTore": 0,
          "auswaertsTore": 0,
          "heimToreNV": 0,
          "auswaertsToreNV": 0,
          "heimElf": 4,
          "auswaertsElf": 3,
          "heimToreWdh": null,
          "auswaertsToreWdh": null,
          "heimToreWdhNV": null,
          "auswaertsToreWdhNV": null,
          "status": "Abgeschlossen",
          "entscheidung": "Elfmeterschiessen",
          "sieger": "Gamma"
        }
      ]
    },
    {
      "reihenfolge": 2,
      "name": "Finale",
      "rundenart": "Finale",
      "anzahlSpiele": 2,
      "abgeschlossen": 1,
      "spiele": [
        {
          "nr": 5,
          "spieltag": null,
          "datum": "2026-07-19",
          "heim": "Alpha;Beta",
          "auswaerts": "Gamma",
          "heimTore": 1,
          "auswaertsTore": 1,
          "heimToreNV": null,
          "auswaertsToreNV": null,
          "heimElf": null,
          "auswaertsElf": null,
          "heimToreWdh": 2,
          "auswaertsToreWdh": 2,
          "heimToreWdhNV": 1,
          "auswaertsToreWdhNV": 0,
          "status": "Abgeschlossen",
          "entscheidung": "Wiederholungsspiel",
          "sieger": "Alpha;Beta"
        },
        {
          "nr": 6,
          "spieltag": null,
          "datum": null,
          "heim": "ID ",
          "auswaerts": "ID ",
          "heimTore": null,
          "auswaertsTore": null,
          "heimToreNV": null,
          "auswaertsToreNV": null,
          "heimElf": null,
          "auswaertsElf": null,
          "heimToreWdh": null,
          "auswaertsToreWdh": null,
          "heimToreWdhNV": null,
          "auswaertsToreWdhNV": null,
          "status": "Verschoben",
          "entscheidung": null,
          "sieger": null
        }
      ]
    }
  ]
}
""";

    // ── Kodierung (#807, K1) ──────────────────────────────────────────────

    /// <summary>Excel erkennt an der UTF-8-BOM die Umlaute; sie gehört zu jeder der drei Ausgaben.</summary>
    [Theory]
    [InlineData("mannschaften")]
    [InlineData("spielplan")]
    [InlineData("turnier")]
    public async Task Export_BeginntMitUtf8Bom(string art)
    {
        TurnierAnlegen();

        Task export = art switch
        {
            "mannschaften" => Service().MannschaftenExportierenCsvAsync(_datei),
            "spielplan" => ExportService().SpielplanExportierenCsvAsync(1, _datei),
            _ => ExportService().TurnierExportierenJsonAsync(1, _datei),
        };
        await export;

        (await File.ReadAllBytesAsync(_datei)).Should().StartWith(new byte[] { 0xEF, 0xBB, 0xBF });
    }

    // ── Import (K2, K3) ───────────────────────────────────────────────────

    private const string ImportKopf =
        "Name;Kurzname;Mannschaftsart;LandFifaCode;OffensivRating;MittelfeldRating;DefensivRating;Heimstaerke;Auswaertsstaerke;Grundausrichtung;Flexibilitaet;Kondition;Nervenstaerke";

    [Fact]
    public async Task Import_DateiFehlt_WirftFileNotFound()
    {
        Func<Task> aktion = () => Service().MannschaftenImportierenAsync(_datei);

        (await aktion.Should().ThrowAsync<FileNotFoundException>()).WithMessage($"Datei nicht gefunden: {_datei}");
    }

    [Fact]
    public async Task Import_NurKopfzeile_WirftKeineDatenzeilen()
    {
        File.WriteAllLines(_datei, [ImportKopf]);

        Func<Task> aktion = () => Service().MannschaftenImportierenAsync(_datei);

        (await aktion.Should().ThrowAsync<InvalidOperationException>()).WithMessage("Die Datei enthält keine Datenzeilen.");
    }

    [Fact]
    public async Task Import_GemischteDatei_ZaehltMeldetUndVerarbeitetDenRest()
    {
        LaenderAnlegen();
        _ctx.Mannschaften.Add(new Mannschaft
        {
            Id = 1, Name = "Vorhanden", Kurzname = "VO", LandId = 1, OffensivRating = 50, MittelfeldRating = 50,
            DefensivRating = 50, Heimstaerke = 50, Auswaertsstaerke = 50, Grundausrichtung = Grundausrichtung.Defensiv,
            Wappen = [9, 9]
        });
        _ctx.SaveChanges();
        File.WriteAllLines(_datei,
        [
            ImportKopf,
            "Neu Eins;N1;Nationalmannschaft;lan;81;82;83;84;85;Offensiv;Flexibel;Stark;Schwach",    // Zeile 2: neu
            "Vorhanden;VX;Verein;ZWE;71;72;73;74;75;;;;",                                          // Zeile 3: aktualisiert
            ";KX;Verein;LAN;70;70;70;75;65;;;;",                                                   // Zeile 4: ungültig
            "Ohne Land;OL;Verein;XXX;70;70;70;75;65;;;;",                                          // Zeile 5: Land unbekannt
            "",                                                                                    // leere Zeile: zählt nicht mit
            "Neu Zwei;N2;Verein;LAN;70;70;70;75;65",                                               // Zeile 6: neu, vier Spalten fehlen
            "Zu Hoch;ZH;Verein;LAN;101;70;70;75;65;;;;"                                            // Zeile 7: Rating zu hoch
        ]);

        var ergebnis = await Service().MannschaftenImportierenAsync(_datei);

        ergebnis.Neu.Should().Be(2);
        ergebnis.Aktualisiert.Should().Be(1);
        ergebnis.Fehler.Should().Be(3);
        // Leere Zeilen fallen vor der Nummerierung weg: die Nummern hinter ihnen rücken um eins nach oben.
        ergebnis.FehlerMeldungen.Should().Equal(
            "Zeile 4: Pflichtfeld 'Name' fehlt oder ist leer.",
            "Zeile 5: Land mit FIFA-Code 'XXX' nicht gefunden.",
            "Zeile 7: OffensivRating muss zwischen 1 und 100 liegen (war: 101).");

        _ctx.ChangeTracker.Clear();
        var alle = await _ctx.Mannschaften.OrderBy(m => m.Id).ToListAsync();
        alle.Select(m => m.Name).Should().Equal("Vorhanden", "Neu Eins", "Neu Zwei");

        var vorhanden = alle[0];
        (vorhanden.Kurzname, vorhanden.LandId, vorhanden.OffensivRating, vorhanden.MittelfeldRating,
            vorhanden.DefensivRating, vorhanden.Heimstaerke, vorhanden.Auswaertsstaerke)
            .Should().Be(("VX", 2, 71, 72, 73, 74, 75));
        vorhanden.Wappen.Should().Equal(9, 9);
        vorhanden.Grundausrichtung.Should().Be(Grundausrichtung.Defensiv, "leere Spalte = unverändert");

        var eins = alle[1];
        (eins.Kurzname, eins.Mannschaftsart, eins.LandId, eins.OffensivRating, eins.MittelfeldRating,
            eins.DefensivRating, eins.Heimstaerke, eins.Auswaertsstaerke)
            .Should().Be(("N1", Mannschaftsart.Nationalmannschaft, 1, 81, 82, 83, 84, 85));
        (eins.Grundausrichtung, eins.Flexibilitaet, eins.Kondition, eins.Nervenstaerke)
            .Should().Be((Grundausrichtung.Offensiv, Flexibilitaet.Flexibel, Kondition.Stark, Nervenstaerke.Schwach));

        var zwei = alle[2];
        (zwei.Mannschaftsart, zwei.Grundausrichtung, zwei.Flexibilitaet, zwei.Kondition, zwei.Nervenstaerke)
            .Should().Be((Mannschaftsart.Verein, Grundausrichtung.Ausgeglichen, Flexibilitaet.Normal, Kondition.Normal,
                Nervenstaerke.Normal), "leere oder fehlende Spalten bei neuen Mannschaften = Standardwerte");
    }

    // ── Export und Reimport (#771) ────────────────────────────────────────

    [Fact]
    public async Task Reimport_NameMitAnfuehrungszeichen_AktualisiertDieVorhandeneMannschaft()
    {
        MannschaftenAnlegen();
        await Service().MannschaftenExportierenCsvAsync(_datei);

        var ergebnis = await Service().MannschaftenImportierenAsync(_datei);

        (ergebnis.Neu, ergebnis.Aktualisiert, ergebnis.Fehler).Should().Be((0, 3, 0));
        _ctx.ChangeTracker.Clear();
        (await _ctx.Mannschaften.OrderBy(m => m.Id).Select(m => m.Name).ToListAsync())
            .Should().Equal("Alpha;Beta", "Gamma", "Auswahl \"Delta\"");
    }

    [Fact]
    public async Task Reimport_NameMitZeilenumbruch_KommtUnveraendertZurueck()
    {
        LaenderAnlegen();
        _ctx.Mannschaften.Add(new Mannschaft
        {
            Id = 1, Name = "Erste Zeile\nZweite; Zeile \"x\"", Kurzname = "ZZ", LandId = 1, OffensivRating = 50,
            MittelfeldRating = 50, DefensivRating = 50, Heimstaerke = 50, Auswaertsstaerke = 50
        });
        _ctx.SaveChanges();
        await Service().MannschaftenExportierenCsvAsync(_datei);

        var ergebnis = await Service().MannschaftenImportierenAsync(_datei);

        (ergebnis.Neu, ergebnis.Aktualisiert, ergebnis.Fehler).Should().Be((0, 1, 0));
        _ctx.ChangeTracker.Clear();
        (await _ctx.Mannschaften.SingleAsync()).Name.Should().Be("Erste Zeile\nZweite; Zeile \"x\"");
    }

    [Fact]
    public async Task Import_NichtGeschlossenesAnfuehrungszeichen_WirftStattRestDerDateiZuVerschlucken()
    {
        LaenderAnlegen();
        File.WriteAllLines(_datei,
        [
            ImportKopf,
            "Verein 5\" Zoll;VZ;Verein;LAN;70;70;70;75;65;;;;",
            "Zweite;ZW;Verein;LAN;70;70;70;75;65;;;;"
        ]);

        Func<Task> aktion = () => Service().MannschaftenImportierenAsync(_datei);

        (await aktion.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*nicht geschlossen*");
    }

    [Fact]
    public async Task Import_CrLfOhneSchlusszeilenumbruch_LiestAlleZeilen()
    {
        LaenderAnlegen();
        File.WriteAllText(_datei,
            ImportKopf + "\r\nEins;E1;Verein;LAN;70;70;70;75;65;;;;\r\n\r\nZwei;Z2;Verein;LAN;70;70;70;75;65;;;;");

        var ergebnis = await Service().MannschaftenImportierenAsync(_datei);

        (ergebnis.Neu, ergebnis.Aktualisiert, ergebnis.Fehler).Should().Be((2, 0, 0));
    }

    [Fact]
    public async Task Import_ZeileNurAusTrennzeichen_WirdAlsFehlerGemeldet()
    {
        LaenderAnlegen();
        File.WriteAllLines(_datei, [ImportKopf, ";;;;;;;;;;;;", "Eins;E1;Verein;LAN;70;70;70;75;65;;;;"]);

        var ergebnis = await Service().MannschaftenImportierenAsync(_datei);

        ergebnis.Neu.Should().Be(1);
        ergebnis.FehlerMeldungen.Should().Contain("Zeile 2: Pflichtfeld 'Name' fehlt oder ist leer.");
    }

    [Fact]
    public async Task Import_FehlendeOptionaleSpalten_NutzenDieStandardwerte()
    {
        LaenderAnlegen();
        File.WriteAllLines(_datei,
        [
            "Name;Kurzname;LandFifaCode;OffensivRating;MittelfeldRating;DefensivRating",
            "Nur Pflicht;NP;LAN;66;67;68"
        ]);

        var ergebnis = await Service().MannschaftenImportierenAsync(_datei);

        (ergebnis.Neu, ergebnis.Aktualisiert, ergebnis.Fehler).Should().Be((1, 0, 0));
        var m = await _ctx.Mannschaften.SingleAsync();
        (m.Kurzname, m.Mannschaftsart, m.Heimstaerke, m.Auswaertsstaerke)
            .Should().Be(("NP", Mannschaftsart.Verein, 75, 65), "Heimstärke 75 und Auswärtsstärke 65 sind die Vorgaben");
    }

    [Fact]
    public async Task Import_FehlerBeimSpeichern_WirdMitZeilennummerGemeldet_DieUebrigenLaufenWeiter()
    {
        LaenderAnlegen();
        File.WriteAllLines(_datei,
        [
            "Name;Kurzname;Mannschaftsart;LandFifaCode;OffensivRating;MittelfeldRating;DefensivRating",
            "Gut Eins;G1;Verein;LAN;70;70;70",
            // Der Name ist länger als die erlaubten 100 Zeichen → der MannschaftService lehnt ab
            new string('X', 300) + ";XX;Verein;LAN;70;70;70",
            "Gut Zwei;G2;Verein;LAN;70;70;70"
        ]);

        var ergebnis = await Service().MannschaftenImportierenAsync(_datei);

        ergebnis.Neu.Should().Be(2);
        ergebnis.Fehler.Should().Be(1);
        ergebnis.FehlerMeldungen.Should().ContainSingle().Which.Should().StartWith("Zeile 3: ");
        (await _ctx.Mannschaften.Select(m => m.Name).ToListAsync()).Should().Equal("Gut Eins", "Gut Zwei");
    }
}
