using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;

namespace Fussballturnierverwaltung.Application.Spielplan;

/// <summary>Schweizer System ab Spieltag 2 (Issue #329 Teil E): die nächste Runde aus dem aktuellen Tabellenstand —
/// die GUI-Aufrufstelle für eine laufende Rundenfolge. Spieltag 1 entsteht aus der Auslosung
/// (<see cref="SpielplanService.GenerierenAusAuslosungAsync"/>); beide nutzen
/// <see cref="SpielplanService.SchweizerRundeGenerierenAsync"/>.</summary>
public class SchweizerRundenfolge(
    IAuslosungRepository auslosungRepository,
    TabellenService tabellenService,
    SpielplanService spielplanService,
    Rechtepruefung rechte,
    IAblaufsperre ablaufsperre)
{
    public async Task<SpielplanErgebnis> NaechsteRundeGenerierenAsync(int turnierRundeId, CancellationToken ct = default)
    {
        await rechte.VerlangenAsync(Berechtigung.SpielplanErzeugen, Turnierteil.Runde, turnierRundeId, ct);
        var runde = await spielplanService.RundeLadenAsync(turnierRundeId, ct);
        await using var sperre = await ablaufsperre.HaltenAsync(runde.TurnierInstanzId, ct);

        // Die Auslosung ist Voraussetzung: aus ihr kennt die Tabelle auch ein Team, das an Spieltag 1 ein Freilos
        // hatte und deshalb noch in keinem Spiel steht (#608) — ohne es würde es nie wieder eingeplant.
        _ = await auslosungRepository.AusgeloesteMannschaftenAsync(runde.TurnierInstanzId, turnierRundeId, ct)
            ?? throw new FachlicheException($"Für Runde '{runde.Name}' wurde noch keine Auslosung abgeschlossen.");
        var tabelle = await tabellenService.TabelleBerechnenAsync(turnierRundeId, ct: ct);

        List<int> sortierteIds = [.. tabelle.Select(e => e.Mannschaft.Id)]; // nach Rang sortiert
        return await spielplanService.SchweizerRundeGenerierenAsync(runde, sortierteIds, ct);
    }
}
