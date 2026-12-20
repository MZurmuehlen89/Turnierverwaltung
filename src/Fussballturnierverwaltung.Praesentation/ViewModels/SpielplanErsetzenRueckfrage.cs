using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Rückfrage vor einer Aktion, die den Spielplan einer Runde ersetzt (Auslosung durchführen, Paarung der
/// Vorbelegung abschließen). Ersetzt wird ohne Rückfrage — wer auslost oder die Paarungen abschließt, will den
/// Spielplan dazu. Nachgefragt wird nur, wenn dabei bereits eingetragene Ergebnisse verloren gingen (z.B. ein
/// automatisch generiertes und schon gespieltes Finale), und dann VOR der Aktion: ein "Nein" danach hinterließe
/// eine abgeschlossene Auslosung mit einem Spielplan, der nicht zu ihr passt.</summary>
public sealed class SpielplanErsetzenRueckfrage(
    SpielplanService spielplanService, SpielplanVerlustVorschau verlustVorschau, IDialogService dialogService,
    ILogger<SpielplanErsetzenRueckfrage> logger)
{
    /// <summary>Vor dem Zurücksetzen einer Auslosung oder Vorbelegung (#405): Gefragt wird nur, wenn tatsächlich
    /// Daten betroffen sind — frisch ausgelost und sofort zurückgesetzt bleibt ohne Dialog.</summary>
    /// <param name="titel">Titel des Dialogs, z.B. "Auslosung zurücksetzen".</param>
    /// <param name="name">Was zurückgesetzt wird.</param>
    public async Task<bool> ZuruecksetzenBestaetigtAsync(int instanzId, int rundeId, string titel, string name)
    {
        SpielplanVerlust verlust;
        using (logger.Vorgang($"Zurücksetzen: Vorschau (Runde {rundeId})"))
            verlust = await verlustVorschau.ErmittelnAsync(instanzId, rundeId);
        return !verlust.DatenBetroffen
            || await dialogService.BestaetigenAsync(titel, $"Soll '{name}' wirklich zurückgesetzt werden?{verlust.Hinweis}");
    }

    /// <param name="titel">Titel des Dialogs, z.B. "Auslosung durchführen".</param>
    /// <param name="vorgang">Satzanfang für das, was den Spielplan ersetzt, z.B. "Die Auslosung".</param>
    /// <param name="verb">Die Aktion in der Schlussfrage, z.B. "auslosen".</param>
    public async Task<bool> ErgebnisVerlustBestaetigtAsync(int rundeId, string titel, string vorgang, string verb)
    {
        var vorhandeneSpiele = await spielplanService.SpielplanAbrufenAsync(rundeId);
        int mitErgebnis = vorhandeneSpiele.Count(s => s.Ergebnis is not null);
        if (mitErgebnis == 0) return true;

        return await dialogService.BestaetigenAsync(
            titel,
            $"Die Runde hat bereits {mitErgebnis} Spiel(e) mit eingetragenem Ergebnis. {vorgang} ersetzt den " +
            $"Spielplan der Runde, diese Ergebnisse gehen dabei verloren. Trotzdem {verb}?");
    }
}
