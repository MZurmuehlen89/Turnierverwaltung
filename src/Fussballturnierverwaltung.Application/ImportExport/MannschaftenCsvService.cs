using System.Text;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Stammdaten.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;
using static Fussballturnierverwaltung.Application.ImportExport.CsvFormat;

namespace Fussballturnierverwaltung.Application.ImportExport;

public record ImportErgebnis(
    int Neu,
    int Aktualisiert,
    int Fehler,
    IReadOnlyList<string> FehlerMeldungen);

public class MannschaftenCsvService(
    IMannschaftRepository mannschaftRepository,
    ILandRepository landRepository,
    MannschaftService mannschaftService,
    ImportValidator importValidator,
    ILogger<MannschaftenCsvService> logger)
{
    // ── IMPORT ────────────────────────────────────────────────────────────

    /// <summary>Importiert Mannschaften aus einer CSV-Datei.</summary>
    public async Task<ImportErgebnis> MannschaftenImportierenAsync(
        string dateipfad, CancellationToken ct = default)
    {
        if (!File.Exists(dateipfad))
            throw new FileNotFoundException($"Datei nicht gefunden: {dateipfad}");

        var zeilen = await File.ReadAllLinesAsync(dateipfad, Encoding.UTF8, ct);
        var datensaetze = ParseCsv(zeilen);

        if (!datensaetze.Any())
            throw new InvalidOperationException("Die Datei enthält keine Datenzeilen.");

        // Alle verfügbaren Länder als FIFA-Code-Lookup laden
        var laender = await landRepository.AlleFindenAsync(ct);
        var landLookup = laender.ToDictionary(
            l => l.FifaCode.ToUpperInvariant(), l => l.Id);

        int neu = 0, aktualisiert = 0;
        var fehlerMeldungen = new List<string>();

        for (int i = 0; i < datensaetze.Count; i++)
        {
            var zeile = datensaetze[i];
            var valErgebnis = importValidator.ValidierenMannschaft(zeile, i + 2);

            if (valErgebnis.IstUngueltig)
            {
                fehlerMeldungen.AddRange(valErgebnis.Fehler);
                continue;
            }

            var fifaCode = Wert(zeile, "LandFifaCode").ToUpperInvariant();
            if (!landLookup.TryGetValue(fifaCode, out int landId))
            {
                fehlerMeldungen.Add($"Zeile {i + 2}: Land mit FIFA-Code '{fifaCode}' nicht gefunden.");
                continue;
            }

            try
            {
                var name     = Wert(zeile, "Name");
                var vorhanden = await mannschaftRepository.FindenNachNameAsync(name, ct);

                if (vorhanden is not null)
                {
                    // Upsert: vorhandene Mannschaft aktualisieren (Mannschaftsart bleibt erhalten)
                    var aktualisierenEingabe = new MannschaftAktualisierenEingabe(
                        Name:             name,
                        Kurzname:         Wert(zeile, "Kurzname"),
                        LandId:           landId,
                        OffensivRating:   ParseInt(zeile, "OffensivRating",   70),
                        MittelfeldRating: ParseInt(zeile, "MittelfeldRating", 70),
                        DefensivRating:   ParseInt(zeile, "DefensivRating",   70),
                        Heimstaerke:      ParseInt(zeile, "Heimstaerke",      75),
                        Auswaertsstaerke: ParseInt(zeile, "Auswaertsstaerke", 65),
                        // Die CSV kennt kein Wappen; null hieße „entfernen“ (so übergibt es die Mannschaftspflege), #681.
                        Wappen:           vorhanden.Wappen,
                        Grundausrichtung: ParseEnum<Grundausrichtung>(zeile, "Grundausrichtung"),
                        Flexibilitaet:    ParseEnum<Flexibilitaet>(zeile, "Flexibilitaet"),
                        Kondition:        ParseEnum<Kondition>(zeile, "Kondition"),
                        Nervenstaerke:    ParseEnum<Nervenstaerke>(zeile, "Nervenstaerke"));

                    await mannschaftService.AktualisierenAsync(vorhanden.Id, aktualisierenEingabe, ct);
                    aktualisiert++;
                }
                else
                {
                    var erstellenEingabe = new MannschaftErstellenEingabe(
                        Name:             name,
                        Kurzname:         Wert(zeile, "Kurzname"),
                        Mannschaftsart:   Enum.TryParse<Mannschaftsart>(
                                              Wert(zeile, "Mannschaftsart", "Verein"), true, out var art)
                                          ? art : Mannschaftsart.Verein,
                        LandId:           landId,
                        OffensivRating:   ParseInt(zeile, "OffensivRating",   70),
                        MittelfeldRating: ParseInt(zeile, "MittelfeldRating", 70),
                        DefensivRating:   ParseInt(zeile, "DefensivRating",   70),
                        Heimstaerke:      ParseInt(zeile, "Heimstaerke",      75),
                        Auswaertsstaerke: ParseInt(zeile, "Auswaertsstaerke", 65),
                        Grundausrichtung: ParseEnum<Grundausrichtung>(zeile, "Grundausrichtung") ?? Grundausrichtung.Ausgeglichen,
                        Flexibilitaet:    ParseEnum<Flexibilitaet>(zeile, "Flexibilitaet") ?? Flexibilitaet.Normal,
                        Kondition:        ParseEnum<Kondition>(zeile, "Kondition") ?? Kondition.Normal,
                        Nervenstaerke:    ParseEnum<Nervenstaerke>(zeile, "Nervenstaerke") ?? Nervenstaerke.Normal);

                    await mannschaftService.ErstellenAsync(erstellenEingabe, ct);
                    neu++;
                }
            }
            catch (Exception ex)
            {
                fehlerMeldungen.Add($"Zeile {i + 2}: {ex.Message}");
            }
        }

        logger.LogInformation(
            "Import abgeschlossen: {Neu} neu, {Akt} aktualisiert, {Err} Fehler.",
            neu, aktualisiert, fehlerMeldungen.Count);

        return new ImportErgebnis(neu, aktualisiert, fehlerMeldungen.Count, fehlerMeldungen);
    }

    // ── EXPORT – Mannschaften ─────────────────────────────────────────────

    /// <summary>Exportiert alle Mannschaften als CSV.</summary>
    public async Task<int> MannschaftenExportierenCsvAsync(
        string dateipfad, CancellationToken ct = default)
    {
        var mannschaften = await mannschaftRepository.AlleFindenMitLandAsync(ct);
        SicherstellenVerzeichnis(dateipfad);

        var sb = new StringBuilder();
        sb.AppendLine(KopfZeile(
            "Name", "Kurzname", "Mannschaftsart", "LandFifaCode",
            "OffensivRating", "MittelfeldRating", "DefensivRating",
            "Heimstaerke", "Auswaertsstaerke", "Grundausrichtung", "Flexibilitaet", "Kondition", "Nervenstaerke"));

        foreach (var m in mannschaften)
        {
            sb.AppendLine(DatenZeile(
                m.Name, m.Kurzname, m.Mannschaftsart.ToString(),
                m.Land?.FifaCode ?? "",
                m.OffensivRating.ToString(), m.MittelfeldRating.ToString(),
                m.DefensivRating.ToString(), m.Heimstaerke.ToString(),
                m.Auswaertsstaerke.ToString(), m.Grundausrichtung.ToString(), m.Flexibilitaet.ToString(), m.Kondition.ToString(),
                m.Nervenstaerke.ToString()));
        }

        await File.WriteAllTextAsync(dateipfad, sb.ToString(), Encoding.UTF8, ct);
        logger.LogInformation("{Anz} Mannschaften nach '{Pfad}' exportiert.", mannschaften.Count, dateipfad);
        return mannschaften.Count;
    }
}
