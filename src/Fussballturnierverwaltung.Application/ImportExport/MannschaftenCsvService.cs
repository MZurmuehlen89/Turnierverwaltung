using System.Text;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Stammdaten.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;
using static Fussballturnierverwaltung.Application.ImportExport.CsvFormat;

namespace Fussballturnierverwaltung.Application.ImportExport;

public record ImportErgebnis(
    int Neu,
    int Aktualisiert,
    int Fehler,
    IReadOnlyList<string> FehlerMeldungen);

#pragma warning disable S107 // Rechte (#659) und Logger sind Querschnitt, fachlich bleiben vier Abhängigkeiten
public class MannschaftenCsvService(
    IMannschaftRepository mannschaftRepository,
    ILandRepository landRepository,
    MannschaftService mannschaftService,
    ImportValidator importValidator,
    IAktuellerBenutzer benutzer,
    ILogger<MannschaftenCsvService> logger)
#pragma warning restore S107
{
    private const int STANDARD_RATING = 70;
    private const int STANDARD_HEIMSTAERKE = 75;
    private const int STANDARD_AUSWAERTSSTAERKE = 65;

    // ── IMPORT ────────────────────────────────────────────────────────────

    /// <summary>Importiert Mannschaften aus einer CSV-Datei; der Strom bleibt offen.</summary>
    public async Task<ImportErgebnis> MannschaftenImportierenAsync(
        Stream quelle, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var datensaetze = await DatensaetzeLesenAsync(quelle, ct);
        var landLookup = await LandLookupLadenAsync(ct);

        var bilanz = new ImportBilanz();
        for (int i = 0; i < datensaetze.Count; i++)
            await ZeileImportierenAsync(datensaetze[i], i + 2, landLookup, bilanz, ct); // +2: Zeile 1 = Header

        logger.LogInformation(
            "Import abgeschlossen: {Neu} neu, {Akt} aktualisiert, {Err} Fehler.",
            bilanz.Neu, bilanz.Aktualisiert, bilanz.FehlerMeldungen.Count);

        return bilanz.Ergebnis();
    }

    private static async Task<IReadOnlyList<IDictionary<string, string>>> DatensaetzeLesenAsync(
        Stream quelle, CancellationToken ct)
    {
        using var leser = new StreamReader(quelle, Encoding.UTF8, leaveOpen: true);
        var text = await leser.ReadToEndAsync(ct);
        var datensaetze = ParseCsv(text);

        if (datensaetze.Count == 0)
            throw new FachlicheException("Die Datei enthält keine Datenzeilen.");

        return datensaetze;
    }

    /// <summary>Alle verfügbaren Länder als FIFA-Code-Lookup.</summary>
    private async Task<Dictionary<string, int>> LandLookupLadenAsync(CancellationToken ct)
    {
        var laender = await landRepository.AlleFindenAsync(ct);
        return laender.ToDictionary(l => l.FifaCode.ToUpperInvariant(), l => l.Id);
    }

    /// <summary>Verarbeitet eine Zeile; ein Fehler landet in der Bilanz, die übrigen Zeilen laufen weiter.</summary>
    private async Task ZeileImportierenAsync(
        IDictionary<string, string> zeile, int zeilennummer, Dictionary<string, int> landLookup,
        ImportBilanz bilanz, CancellationToken ct)
    {
        var valErgebnis = importValidator.ValidierenMannschaft(zeile, zeilennummer);
        if (valErgebnis.IstUngueltig)
        {
            bilanz.FehlerMeldungen.AddRange(valErgebnis.Fehler);
            return;
        }

        var fifaCode = Wert(zeile, "LandFifaCode").ToUpperInvariant();
        if (!landLookup.TryGetValue(fifaCode, out int landId))
        {
            bilanz.FehlerMeldungen.Add($"Zeile {zeilennummer}: Land mit FIFA-Code '{fifaCode}' nicht gefunden.");
            return;
        }

        try
        {
            await MannschaftSpeichernAsync(zeile, landId, bilanz, ct);
        }
        catch (Exception ex)
        {
            if (Nutzermeldung.Aus(ex) is null) logger.LogError(ex, "CSV-Import: Zeile {Zeile} fehlgeschlagen.", zeilennummer);
            bilanz.FehlerMeldungen.Add($"Zeile {zeilennummer}: {Nutzermeldung.Anzeige(ex)}");
        }
    }

    private async Task MannschaftSpeichernAsync(
        IDictionary<string, string> zeile, int landId, ImportBilanz bilanz, CancellationToken ct)
    {
        var name = Wert(zeile, "Name");
        var vorhanden = await mannschaftRepository.FindenNachNameAsync(name, ct);

        if (vorhanden is not null)
        {
            // Upsert: vorhandene Mannschaft aktualisieren (Mannschaftsart bleibt erhalten)
            await mannschaftService.AktualisierenAsync(
                vorhanden.Id, AktualisierenEingabe(zeile, name, landId, vorhanden.Wappen), ct);
            bilanz.Aktualisiert++;
        }
        else
        {
            await mannschaftService.ErstellenAsync(ErstellenEingabe(zeile, name, landId), ct);
            bilanz.Neu++;
        }
    }

    private static MannschaftAktualisierenEingabe AktualisierenEingabe(
        IDictionary<string, string> zeile, string name, int landId, byte[]? wappen) => new(
        Name:             name,
        Kurzname:         Wert(zeile, "Kurzname"),
        LandId:           landId,
        OffensivRating:   ParseInt(zeile, "OffensivRating",   STANDARD_RATING),
        MittelfeldRating: ParseInt(zeile, "MittelfeldRating", STANDARD_RATING),
        DefensivRating:   ParseInt(zeile, "DefensivRating",   STANDARD_RATING),
        Heimstaerke:      ParseInt(zeile, "Heimstaerke",      STANDARD_HEIMSTAERKE),
        Auswaertsstaerke: ParseInt(zeile, "Auswaertsstaerke", STANDARD_AUSWAERTSSTAERKE),
        // Die CSV kennt kein Wappen; null hieße „entfernen“ (so übergibt es die Mannschaftspflege), #681.
        Wappen:           wappen,
        // Fehlt die Spalte, bleibt die Spielweise der vorhandenen Mannschaft unverändert (null).
        Grundausrichtung: ParseEnum<Grundausrichtung>(zeile, "Grundausrichtung"),
        Flexibilitaet:    ParseEnum<Flexibilitaet>(zeile, "Flexibilitaet"),
        Kondition:        ParseEnum<Kondition>(zeile, "Kondition"),
        Nervenstaerke:    ParseEnum<Nervenstaerke>(zeile, "Nervenstaerke"));

    private static MannschaftErstellenEingabe ErstellenEingabe(
        IDictionary<string, string> zeile, string name, int landId) => new(
        Name:             name,
        Kurzname:         Wert(zeile, "Kurzname"),
        Mannschaftsart:   Enum.TryParse<Mannschaftsart>(Wert(zeile, "Mannschaftsart", "Verein"), true, out var art)
                              ? art : Mannschaftsart.Verein,
        LandId:           landId,
        OffensivRating:   ParseInt(zeile, "OffensivRating",   STANDARD_RATING),
        MittelfeldRating: ParseInt(zeile, "MittelfeldRating", STANDARD_RATING),
        DefensivRating:   ParseInt(zeile, "DefensivRating",   STANDARD_RATING),
        Heimstaerke:      ParseInt(zeile, "Heimstaerke",      STANDARD_HEIMSTAERKE),
        Auswaertsstaerke: ParseInt(zeile, "Auswaertsstaerke", STANDARD_AUSWAERTSSTAERKE),
        Grundausrichtung: ParseEnum<Grundausrichtung>(zeile, "Grundausrichtung") ?? Grundausrichtung.Ausgeglichen,
        Flexibilitaet:    ParseEnum<Flexibilitaet>(zeile, "Flexibilitaet") ?? Flexibilitaet.Normal,
        Kondition:        ParseEnum<Kondition>(zeile, "Kondition") ?? Kondition.Normal,
        Nervenstaerke:    ParseEnum<Nervenstaerke>(zeile, "Nervenstaerke") ?? Nervenstaerke.Normal);

    /// <summary>Zählt, was der Import neu angelegt, aktualisiert und abgelehnt hat.</summary>
    private sealed class ImportBilanz
    {
        public int Neu { get; set; }
        public int Aktualisiert { get; set; }
        public List<string> FehlerMeldungen { get; } = [];

        public ImportErgebnis Ergebnis() => new(Neu, Aktualisiert, FehlerMeldungen.Count, FehlerMeldungen);
    }

    // ── EXPORT – Mannschaften ─────────────────────────────────────────────

    /// <summary>Exportiert alle Mannschaften als CSV.</summary>
    public async Task<int> MannschaftenExportierenCsvAsync(
        Stream ziel, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.StammdatenVerwalten);
        var mannschaften = await mannschaftRepository.AlleFindenMitLandAsync(ct);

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

        await SchreibenAsync(ziel, sb.ToString(), ct);
        logger.LogInformation("{Anz} Mannschaften exportiert.", mannschaften.Count);
        return mannschaften.Count;
    }
}
