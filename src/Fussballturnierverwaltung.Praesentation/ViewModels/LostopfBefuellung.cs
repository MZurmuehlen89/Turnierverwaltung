using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>„Töpfe automatisch befüllen“ (#119): legt die noch verfügbaren Mannschaften nach einer Rangliste in die
/// Lostöpfe einer Auslosung. Aus <see cref="LostopfArbeitsbereichViewModel"/> herausgezogen (#573); läuft unter dem
/// DbContext-Schutz des Aufrufers und lädt das Detail nicht selbst neu. Welche Mannschaften eine erste Runde mit Quoten
/// bekommt, entscheidet seit #576 der Teilnehmerpool — verfügbar sind dann nur noch seine Teams ohne Topf.</summary>
public class LostopfBefuellung(
    AuslosungService auslosungService,
    RanglisteService ranglisteService,
    TurnierInstanzService instanzService,
    ILogger<LostopfBefuellung> logger)
{
    /// <summary>
    /// Verteilt die aktuell noch unzugeordneten Mannschaften (<paramref name="verfuegbar"/>, noch offene Platzhalter
    /// ausgenommen) anhand der Rangliste auf die Lostöpfe: die bestplatzierten Teams zuerst in Topf 1, die nächsten
    /// in Topf 2 usw. Bereits manuell zugeordnete Teams bleiben unangetastet — es wird nur ergänzt, was noch in
    /// "Verfügbar" steht. Teams ohne Ranglisten-Eintrag werden ans Ende einsortiert (landen tendenziell im letzten
    /// Topf). Den Titelverteidiger des Turniers setzt sie in Topf 1, wenn die Runde das vorgibt
    /// (UEFA-Champions-League-Ligaphase). Liefert eine Fehlermeldung oder <c>null</c>.
    /// </summary>
    public async Task<string?> NachRanglisteBefuellenAsync(Auslosung detail, int ranglisteId, IReadOnlyList<TeilnehmerAnzeige> verfuegbar)
    {
        // Legt Team für Team in die Töpfe (je ein Speichern): ohne Vorgang meldete die Seite währenddessen „Bereit“ (#631)
        using var vorgang = logger.Vorgang($"Töpfe nach Rangliste befüllen (Auslosung {detail.Id})", "Töpfe werden befüllt …");
        if (detail.Lostoepfe.Count == 0)
            return "Diese Auslosung hat keine Lostöpfe.";

        var rangliste = await ranglisteService.FindenNachIdAsync(ranglisteId);
        if (rangliste is null) return null;

        var rangProMannschaft = rangliste.Eintraege.ToDictionary(e => e.MannschaftId, e => e.Rang);
        if (LostopfVorbelegung.NachProfigrenzeTeilen(detail, rangliste.ProfigrenzeSpielklasse))
            return await NachProfigrenzeBefuellenAsync(detail, rangliste, rangProMannschaft, verfuegbar);

        var instanz = await instanzService.FindenNachIdMitRundenAsync(detail.TurnierInstanzId);
        // Mit offenen Platzhaltern steht der Teilnehmerkreis noch nicht fest: ein Meister hinter einem Platzhalter
        // darf nicht als Nichtteilnehmer übersprungen werden.
        IReadOnlySet<int>? teilnehmerKreis = verfuegbar.Any(t => t.SpielendeMannschaftId is null)
            ? null
            : verfuegbar.Select(t => t.SpielendeMannschaftId)
                .Concat(detail.Lostoepfe.SelectMany(l => l.Eintraege).Select(e => e.MannschaftId))
                .OfType<int>().ToHashSet();
        var vorabInTopf1 = await VorabInTopf1Async(detail, instanz, ranglisteService, teilnehmerKreis);
        var teamsZuVerteilen = TeamsZuVerteilen(detail, verfuegbar, rangProMannschaft, vorabInTopf1);
        if (teamsZuVerteilen.Count == 0)
            return "Keine verfügbaren Mannschaften zum Zuordnen.";

        await VerteilenAsync(detail, teamsZuVerteilen, rangProMannschaft, vorabInTopf1);
        return null;
    }

    // DFB-Pokal ab der 2. Runde (#470): Profis in Topf 1, Amateure in Topf 2. Die Spielklasse eines Siegers steht erst
    // fest, wenn sein Spiel entschieden ist — solange ein Platzhalter offen ist, teilt die Automatik nicht.
    private async Task<string?> NachProfigrenzeBefuellenAsync(
        Auslosung detail, Rangliste rangliste, Dictionary<int, int> rangProMannschaft, IReadOnlyList<TeilnehmerAnzeige> verfuegbar)
    {
        if (verfuegbar.Any(t => t.SpielendeMannschaftId is null))
            return "Die Lostöpfe teilen sich nach Spielklasse (Profis gegen Amateure). Das geht erst, wenn alle " +
                   "Teilnehmer feststehen – bitte zuerst die Vorrunde abschließen.";

        var teamsZuVerteilen = TeamsZuVerteilen(detail, verfuegbar, rangProMannschaft, []);
        if (teamsZuVerteilen.Count == 0)
            return "Keine verfügbaren Mannschaften zum Zuordnen.";

        var teilnehmerJeMannschaft = teamsZuVerteilen.ToDictionary(t => t.SpielendeMannschaftId!.Value);
        var verteilung = LostopfVorbelegung.NachProfigrenzeVerteilen(
            [.. teilnehmerJeMannschaft.Keys], rangProMannschaft, Spielklassen.Aus(rangliste));
        await EinlegenAsync(detail, verteilung, teilnehmerJeMannschaft);
        return null;
    }

    private async Task VerteilenAsync(
        Auslosung detail, List<TeilnehmerAnzeige> teamsZuVerteilen, Dictionary<int, int> rangProMannschaft, IReadOnlyList<int> vorabInTopf1)
    {
        // Gruppenköpfe, die das Programm schon in Topf 1 gelegt hat (#487), zählen bei der Aufteilung mit — sonst
        // bekäme Topf 1 ein Team zu viel. Sie selbst werden nicht noch einmal eingelegt.
        var toepfe = detail.Lostoepfe.OrderBy(l => l.Reihenfolge).ToList();
        var schonInTopf1 = toepfe[0].Eintraege
            .Where(e => e.MannschaftId is { } id && vorabInTopf1.Contains(id))
            .Select(e => e.MannschaftId!.Value);
        var teilnehmerJeMannschaft = teamsZuVerteilen.ToDictionary(t => t.SpielendeMannschaftId!.Value);
        var gruppenplatzProMannschaft = teamsZuVerteilen
            .Where(t => Gruppenplatz(t).HasValue)
            .ToDictionary(t => t.SpielendeMannschaftId!.Value, t => Gruppenplatz(t)!.Value);
        var verteilung = LostopfVorbelegung.Verteilen(
            [.. schonInTopf1, .. teilnehmerJeMannschaft.Keys], rangProMannschaft, toepfe.Count, vorabInTopf1,
            gruppenplatzProMannschaft);
        await EinlegenAsync(detail, verteilung, teilnehmerJeMannschaft);
    }

    private async Task EinlegenAsync(
        Auslosung detail, IReadOnlyList<IReadOnlyList<int>> verteilung, Dictionary<int, TeilnehmerAnzeige> teilnehmerJeMannschaft)
    {
        var toepfe = detail.Lostoepfe.OrderBy(l => l.Reihenfolge).ToList();
        for (int topfIndex = 0; topfIndex < toepfe.Count; topfIndex++)
        {
            foreach (var mannschaftId in verteilung[topfIndex])
                if (teilnehmerJeMannschaft.TryGetValue(mannschaftId, out var teilnehmer))
                    await auslosungService.InTopfLegenAsync(detail.Id, toepfe[topfIndex].Id, teilnehmer);
        }
    }

    /// <summary>Wer nach der Topfregel der Runde (#577) vorab in Topf 1 kommt — beim Befüllen wie im Vorschlag des
    /// Teilnehmerpools (#576). Die Meister der Top-Länder holt sie nur bei der dritten Regel aus der Datenbank.
    /// <paramref name="teilnehmerIds"/>: Teilnehmerkreis der Runde, <c>null</c> = unbekannt.</summary>
    internal static async Task<IReadOnlyList<int>> VorabInTopf1Async(
        Auslosung detail, TurnierInstanz? instanz, RanglisteService ranglisteService, IReadOnlySet<int>? teilnehmerIds)
    {
        if (detail.TurnierRunde is not { } runde || instanz is null) return [];

        IReadOnlyList<int?> meisterJeLand =
            runde is { Topfregel: Topfregel.TitelverteidigerUndMeisterTopLaender, LaenderRanglisteId: { } laenderRangliste }
                ? await ranglisteService.MeisterJeLandAbrufenAsync(laenderRangliste)
                : [];
        return Topf1Vorgabe.Bestimmen(
            runde,
            [.. instanz.Gastgeber.OrderBy(g => g.Id).Select(g => g.MannschaftId)],
            [.. instanz.Titelverteidiger.OrderBy(t => t.Id).Select(t => t.MannschaftId)],
            meisterJeLand,
            teilnehmerIds);
    }

    /// <summary>Noch verfügbare Mannschaften in Setzreihenfolge (vorab für Topf 1, dann Gruppenplatz, dann Rang, dann Name) — höchstens
    /// so viele, wie der Runde noch fehlen. Ein Platzhalter zählt mit der Mannschaft, die ihn sicher besetzt (#483),
    /// und kommt als Platzhalter in den Topf.</summary>
    private static List<TeilnehmerAnzeige> TeamsZuVerteilen(
        Auslosung detail, IReadOnlyList<TeilnehmerAnzeige> verfuegbar, Dictionary<int, int> rangProMannschaft, IReadOnlyList<int> vorabInTopf1)
    {
        var teams = verfuegbar
            .Where(t => t.SpielendeMannschaftId.HasValue)
            .OrderBy(t => vorabInTopf1.Contains(t.SpielendeMannschaftId!.Value) ? 0 : 1)
            .ThenBy(t => Gruppenplatz(t) ?? int.MaxValue)
            .ThenBy(t => rangProMannschaft.TryGetValue(t.SpielendeMannschaftId!.Value, out var rang) ? rang : int.MaxValue)
            .ThenBy(t => t.SortierName);

        int teamsBenoetigt = detail.TurnierRunde?.EingangsMannschaftsanzahl ?? 0;
        int teamsZugewiesen = detail.Lostoepfe.SelectMany(l => l.Eintraege).Count();
        return teamsBenoetigt > 0
            ? teams.Take(Math.Max(0, teamsBenoetigt - teamsZugewiesen)).ToList()
            : teams.ToList();
    }

    /// <summary>Platz in der Gruppe, aus der ein Platzhalter stammt („2. Gruppe B“ → 2), sonst null (#565).</summary>
    private static int? Gruppenplatz(TeilnehmerAnzeige teilnehmer) =>
        teilnehmer.IstPlatzhalter ? GruppenHerkunft.AusPlatzhalter(teilnehmer.Name)?.Platz : null;
}

/// <summary>Einen Teilnehmer der Verfügbar-Liste in einen Lostopf legen — als Mannschaft oder als Platzhalter.</summary>
public static class LostopfEinlage
{
    public static Task InTopfLegenAsync(this AuslosungService auslosungService, int auslosungId, int topfId, TeilnehmerAnzeige teilnehmer) =>
        teilnehmer.MannschaftId.HasValue
            ? auslosungService.MannschaftZuLostopfHinzufuegenAsync(auslosungId, topfId, teilnehmer.MannschaftId.Value)
            : auslosungService.PlatzhalterZuLostopfHinzufuegenAsync(auslosungId, topfId, teilnehmer.Name);
}
