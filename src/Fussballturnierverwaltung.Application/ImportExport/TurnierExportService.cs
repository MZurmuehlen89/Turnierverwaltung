using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;
using static Fussballturnierverwaltung.Application.ImportExport.CsvFormat;

namespace Fussballturnierverwaltung.Application.ImportExport;

/// <summary>Exportiert ein Turnier als Spielplan-CSV oder als JSON (#510).</summary>
public class TurnierExportService(
    ISpielRepository spielRepository,
    ITurnierInstanzRepository instanzRepository,
    ILogger<TurnierExportService> logger)
{
    private static readonly JsonSerializerOptions JsonOptionen = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    // ── EXPORT – Spielplan ────────────────────────────────────────────────

    /// <summary>Exportiert alle Spiele eines Turniers als CSV (mit Ergebnissen).</summary>
    public async Task<int> SpielplanExportierenCsvAsync(
        int turnierInstanzId, string dateipfad, CancellationToken ct = default)
    {
        var instanz = await instanzRepository.FindenNachIdMitRundenAsync(turnierInstanzId, ct)
            ?? throw new InvalidOperationException($"Turnier {turnierInstanzId} nicht gefunden.");

        SicherstellenVerzeichnis(dateipfad);

        var sb = new StringBuilder();
        sb.AppendLine(KopfZeile(
            "Turnier", "Saison", "Runde", "SpielNr", "Spieltag",
            "Heim", "Auswaerts",
            "HeimTore", "AuswaertsTore", "HeimToreNV", "AuswaertsToreNV",
            "HeimElf", "AuswaertsElf",
            "HeimWdh", "AuswaertsWdh", "HeimWdhNV", "AuswaertsWdhNV",
            "Status", "Entscheidung"));

        int gesamt = 0;
        foreach (var runde in instanz.Runden.OrderBy(r => r.Reihenfolge))
        {
            var spiele = await spielRepository.AlleNachRundeAsync(runde.Id, ct);
            foreach (var s in spiele)
            {
                var e = s.Ergebnis;
                sb.AppendLine(DatenZeile(
                    instanz.Name, instanz.SaisonOderJahr, runde.Name,
                    s.Spielnummer.ToString(),
                    s.Spieltag?.ToString() ?? "",
                    s.HeimMannschaft?.Name     ?? s.HeimPlatzhalterName     ?? $"ID {s.HeimMannschaftId}",
                    s.AuswaertsMannschaft?.Name ?? s.AuswaertsPlatzhalterName ?? $"ID {s.AuswaertsMannschaftId}",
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
                    e?.EntscheidungArt.ToString() ?? ""));
                gesamt++;
            }
        }

        await File.WriteAllTextAsync(dateipfad, sb.ToString(), Encoding.UTF8, ct);
        logger.LogInformation("{Anz} Spiele nach '{Pfad}' exportiert.", gesamt, dateipfad);
        return gesamt;
    }

    // ── EXPORT – Turnier JSON ─────────────────────────────────────────────

    /// <summary>Exportiert vollständige Turnierdaten (Runden, Spiele, Ergebnisse) als JSON.</summary>
    public async Task TurnierExportierenJsonAsync(
        int turnierInstanzId, string dateipfad, CancellationToken ct = default)
    {
        var instanz = await instanzRepository.FindenNachIdMitRundenAsync(turnierInstanzId, ct)
            ?? throw new InvalidOperationException($"Turnier {turnierInstanzId} nicht gefunden.");

        SicherstellenVerzeichnis(dateipfad);

        var rundenDtos = new List<object>();

        foreach (var runde in instanz.Runden.OrderBy(r => r.Reihenfolge))
        {
            var spiele = await spielRepository.AlleNachRundeAsync(runde.Id, ct);

            var spieleDtos = spiele.Select(s =>
            {
                var e = s.Ergebnis;
                return (object)new
                {
                    nr              = s.Spielnummer,
                    spieltag        = s.Spieltag,
                    datum           = s.Datum?.ToString("yyyy-MM-dd"),
                    heim            = s.HeimMannschaft?.Name     ?? s.HeimPlatzhalterName     ?? $"ID {s.HeimMannschaftId}",
                    auswaerts       = s.AuswaertsMannschaft?.Name ?? s.AuswaertsPlatzhalterName ?? $"ID {s.AuswaertsMannschaftId}",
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
                    sieger          = e?.SiegerMannschaft?.Name
                };
            }).ToList();

            rundenDtos.Add(new
            {
                reihenfolge = runde.Reihenfolge,
                name        = runde.Name,
                rundenart   = runde.Rundenart.ToString(),
                anzahlSpiele = spiele.Count,
                abgeschlossen = spiele.Count(s => s.Status == SpielStatus.Abgeschlossen),
                spiele      = spieleDtos
            });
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
        await File.WriteAllTextAsync(dateipfad, json, Encoding.UTF8, ct);

        logger.LogInformation("Turnier '{Name}' nach '{Pfad}' exportiert.", instanz.Name, dateipfad);
    }
}
