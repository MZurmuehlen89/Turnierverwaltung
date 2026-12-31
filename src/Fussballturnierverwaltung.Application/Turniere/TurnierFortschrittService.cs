using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Turniere;

public class TurnierFortschrittService(
    ITurnierRundeRepository rundeRepository,
    ISpielRepository spielRepository)
{
    // Eine Runde gilt als abgeschlossen, wenn ihr Spielplan generiert ist und alle Spiele
    // den Status Abgeschlossen haben.
    /// <param name="rundeId">Die gezeigte Runde: Wann und von wem ihr Spielplan erzeugt wurde, steht an ihren
    /// Spielen (#660).</param>
    public async Task<TurnierFortschritt> FortschrittAbrufenAsync(
        int turnierInstanzId, int? rundeId = null, CancellationToken ct = default)
    {
        var runden = await rundeRepository.AlleNachInstanzAsync(turnierInstanzId, ct);
        var spiele = await spielRepository.AlleNachInstanzAsync(turnierInstanzId, ct);
        var spieleNachRunde = spiele.ToLookup(s => s.TurnierRundeId);

        int rundenAbgeschlossen = runden.Count(r =>
        {
            var rundenSpiele = spieleNachRunde[r.Id];
            return rundenSpiele.Any() && rundenSpiele.All(s => s.Status == SpielStatus.Abgeschlossen);
        });

        // Ohne Angabe steht vorn: Hat die Runde ein Spiel aus dem Bestand, ist ihre Erzeugung unbekannt.
        var erstes = rundeId is { } id ? spieleNachRunde[id].OrderBy(s => s.AngelegtAm).FirstOrDefault() : null;

        return new TurnierFortschritt(
            RundenAbgeschlossen: rundenAbgeschlossen,
            RundenGesamt: runden.Count,
            SpieleGespielt: spiele.Count(s => s.Status == SpielStatus.Abgeschlossen),
            SpieleGesamt: spiele.Count,
            ErzeugtAm: erstes?.AngelegtAm,
            ErzeugtVonNummer: erstes?.AngelegtVonNummer);
    }
}
