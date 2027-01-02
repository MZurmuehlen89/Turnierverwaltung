using Fussballturnierverwaltung.Application.Validierung;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;
using static Fussballturnierverwaltung.Application.ImportExport.CsvFormat;

namespace Fussballturnierverwaltung.Application.ImportExport;

/// <summary>Exportiert ein Turnier als Spielplan-CSV oder als JSON (#510).</summary>
public class TurnierExportService(
    ISpielRepository spielRepository,
    ITurnierInstanzRepository instanzRepository,
    IAktuellerBenutzer benutzer,
    ILogger<TurnierExportService> logger)
{
    private static readonly JsonSerializerOptions JsonOptionen = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    private static readonly string[] SpielplanSpalten =
    [
        "Turnier", "Saison", "Runde", "SpielNr", "Spieltag",
        "Heim", "Auswaerts",
        "HeimTore", "AuswaertsTore", "HeimToreNV", "AuswaertsToreNV",
        "HeimElf", "AuswaertsElf",
        "HeimWdh", "AuswaertsWdh", "HeimWdhNV", "AuswaertsWdhNV",
        "Status", "Entscheidung",
        "EntscheidungsspielUmPlatz", "NeutralerPlatz"
    ];

    // ── Spielplan-CSV ─────────────────────────────────────────────────────

    /// <summary>Exportiert alle Spiele eines Turniers als CSV (mit Ergebnissen).</summary>
    public async Task<int> SpielplanExportierenCsvAsync(
        int turnierInstanzId, Stream ziel, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.TurniereExportieren, turnierInstanzId);
        var instanz = await InstanzLadenAsync(turnierInstanzId, ct);

        var sb = new StringBuilder();
        sb.AppendLine(KopfZeile(SpielplanSpalten));

        int gesamt = 0;
        foreach (var runde in RundenGeordnet(instanz))
        {
            var spiele = await spielRepository.AlleNachRundeAsync(runde.Id, ct);
            foreach (var spiel in spiele)
            {
                sb.AppendLine(SpielplanZeile(instanz, runde, spiel));
                gesamt++;
            }
        }

        await SchreibenAsync(ziel, sb.ToString(), ct);
        logger.LogInformation("{Anz} Spiele exportiert.", gesamt);
        return gesamt;
    }

    private static string SpielplanZeile(TurnierInstanz instanz, TurnierRunde runde, Spiel s)
    {
        var e = s.Ergebnis;
        return DatenZeile(
            instanz.Name, instanz.SaisonOderJahr, runde.Name,
            s.Spielnummer.ToString(),
            s.Spieltag?.ToString() ?? "",
            HeimName(s),
            AuswaertsName(s),
            e?.HeimToreRegulaer.ToString()             ?? "",
            e?.AuswaertsToreRegulaer.ToString()        ?? "",
            e?.HeimToreVerlaengerung?.ToString()        ?? "",
            e?.AuswaertsToreVerlaengerung?.ToString()   ?? "",
            e?.HeimElfmetertore?.ToString()             ?? "",
            e?.AuswaertsElfmetertore?.ToString()        ?? "",
            e?.HeimToreWiederholung?.ToString()                   ?? "",
            e?.AuswaertsToreWiederholung?.ToString()              ?? "",
            e?.HeimToreWiederholungVerlaengerung?.ToString()      ?? "",
            e?.AuswaertsToreWiederholungVerlaengerung?.ToString() ?? "",
            s.Status.ToString(),
            e?.EntscheidungArt.ToString() ?? "",
            s.EntscheidetPlatz?.ToString() ?? "",
            s.AufNeutralemPlatz(runde) ? "ja" : "nein");
    }

    // ── Turnier-JSON ──────────────────────────────────────────────────────

    /// <summary>Exportiert vollständige Turnierdaten (Runden, Spiele, Ergebnisse) als JSON.</summary>
    public async Task TurnierExportierenJsonAsync(
        int turnierInstanzId, Stream ziel, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.TurniereExportieren, turnierInstanzId);
        var instanz = await InstanzLadenAsync(turnierInstanzId, ct);

        var rundenDtos = new List<object>();
        foreach (var runde in RundenGeordnet(instanz))
        {
            var spiele = await spielRepository.AlleNachRundeAsync(runde.Id, ct);
            rundenDtos.Add(JsonRunde(runde, spiele));
        }

        var export = new
        {
            turnier       = instanz.Name,
            saison        = instanz.SaisonOderJahr,
            status        = instanz.Status.ToString(),
            exportiertAm  = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            runden        = rundenDtos
        };

        var json = JsonSerializer.Serialize(export, JsonOptionen);
        await SchreibenAsync(ziel, json, ct);

        logger.LogInformation("Turnier '{Name}' exportiert.", instanz.Name);
    }

    // Die anonymen Typen bleiben: benannte Typen würden Namen oder Reihenfolge der JSON-Eigenschaften verändern.
    private static object JsonRunde(TurnierRunde runde, IReadOnlyList<Spiel> spiele) => new
    {
        reihenfolge = runde.Reihenfolge,
        name        = runde.Name,
        rundenart   = runde.Rundenart.ToString(),
        anzahlSpiele = spiele.Count,
        abgeschlossen = spiele.Count(s => s.Status == SpielStatus.Abgeschlossen),
        spiele      = spiele.Select(s => JsonSpiel(runde, s)).ToList()
    };

    private static object JsonSpiel(TurnierRunde runde, Spiel s)
    {
        var e = s.Ergebnis;
        return new
        {
            nr              = s.Spielnummer,
            spieltag        = s.Spieltag,
            datum           = s.Datum?.ToString("yyyy-MM-dd"),
            heim            = HeimName(s),
            auswaerts       = AuswaertsName(s),
            heimTore        = e?.HeimToreRegulaer,
            auswaertsTore   = e?.AuswaertsToreRegulaer,
            heimToreNV      = e?.HeimToreVerlaengerung,
            auswaertsToreNV = e?.AuswaertsToreVerlaengerung,
            heimElf         = e?.HeimElfmetertore,
            auswaertsElf    = e?.AuswaertsElfmetertore,
            heimToreWdh        = e?.HeimToreWiederholung,
            auswaertsToreWdh   = e?.AuswaertsToreWiederholung,
            heimToreWdhNV      = e?.HeimToreWiederholungVerlaengerung,
            auswaertsToreWdhNV = e?.AuswaertsToreWiederholungVerlaengerung,
            status          = s.Status.ToString(),
            entscheidung    = e?.EntscheidungArt.ToString(),
            sieger          = e?.SiegerMannschaft?.Name,
            entscheidungsspielUmPlatz = s.EntscheidetPlatz,
            neutralerPlatz  = s.AufNeutralemPlatz(runde)
        };
    }

    // ── Gemeinsames ───────────────────────────────────────────────────────

    private async Task<TurnierInstanz> InstanzLadenAsync(int turnierInstanzId, CancellationToken ct)
        => await instanzRepository.FindenNachIdMitRundenAsync(turnierInstanzId, ct)
            ?? throw new FachlicheException($"Turnier {turnierInstanzId} nicht gefunden.");

    private static IEnumerable<TurnierRunde> RundenGeordnet(TurnierInstanz instanz)
        => instanz.Runden.OrderBy(r => r.Reihenfolge);

    private static string HeimName(Spiel s)
        => Mannschaftsname(s.HeimMannschaft, s.HeimPlatzhalterName, s.HeimMannschaftId);

    private static string AuswaertsName(Spiel s)
        => Mannschaftsname(s.AuswaertsMannschaft, s.AuswaertsPlatzhalterName, s.AuswaertsMannschaftId);

    /// <summary>Mannschaft, sonst Platzhalter, sonst die ID (ein Spiel kann noch ohne Mannschaft sein).</summary>
    private static string Mannschaftsname(Mannschaft? mannschaft, string? platzhalter, int? mannschaftId)
        => mannschaft?.Name ?? platzhalter ?? $"ID {mannschaftId}";
}
