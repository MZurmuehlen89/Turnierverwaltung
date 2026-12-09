using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Turniere;

public class TurnierFortschrittService(
    ITurnierRundeRepository rundeRepository,
    ISpielRepository spielRepository)
{
    // Eine Runde gilt als abgeschlossen, wenn ihr Spielplan generiert ist und alle Spiele
    // den Status Abgeschlossen haben.
    public async Task<TurnierFortschritt> FortschrittAbrufenAsync(int turnierInstanzId, CancellationToken ct = default)
    {
        var runden = await rundeRepository.AlleNachInstanzAsync(turnierInstanzId, ct);
        var spiele = await spielRepository.AlleNachInstanzAsync(turnierInstanzId, ct);
        var spieleNachRunde = spiele.ToLookup(s => s.TurnierRundeId);

        int rundenAbgeschlossen = runden.Count(r =>
        {
            var rundenSpiele = spieleNachRunde[r.Id];
            return rundenSpiele.Any() && rundenSpiele.All(s => s.Status == SpielStatus.Abgeschlossen);
        });

        return new TurnierFortschritt(
            RundenAbgeschlossen: rundenAbgeschlossen,
            RundenGesamt: runden.Count,
            SpieleGespielt: spiele.Count(s => s.Status == SpielStatus.Abgeschlossen),
            SpieleGesamt: spiele.Count);
    }
}
