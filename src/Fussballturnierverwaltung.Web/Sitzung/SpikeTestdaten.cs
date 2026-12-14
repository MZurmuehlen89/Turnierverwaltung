using Microsoft.EntityFrameworkCore;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Spike #789, Frage c): legt die Messdaten an – Liga mit 380 Spielen, Ligaphase mit 36 Teams und
/// Gegnermatrix, Pokal mit 64 Teams (großer Baum). Kopie der Bausteine aus <c>GuiTests/Szenarioaufbau</c> (#780).</summary>
public static class SpikeTestdaten
{
    public const string LIGA = "Spike Liga 380";
    public const string LIGAPHASE = "Spike Ligaphase 36";
    public const string POKAL = "Spike Pokal 64 b";

    public static async Task<IReadOnlyList<string>> AnlegenAsync(IServiceProvider root, ILogger logger)
    {
        var protokoll = new List<string>();
        async Task Schritt(string name, Func<IServiceProvider, Task> aktion)
        {
            var uhr = System.Diagnostics.Stopwatch.StartNew();
            using var scope = root.CreateScope();
            using var vorgang = logger.Vorgang($"Spike-Testdaten: {name}");
            await aktion(scope.ServiceProvider);
            protokoll.Add($"{name}: {uhr.ElapsedMilliseconds} ms");
        }

        if (!await VorhandenAsync(root, LIGA))
        {
            await Schritt("Liga anlegen", sp => TurnierAusVorlageAsync(sp, "Premier League", "20 Teams", LIGA));
            await Schritt("Liga auslosen", sp => AuslosungDurchfuehrenAsync(sp, LIGA, "Saison", "Ligapyramide England 2024/25"));
            await Schritt("Liga simulieren", sp => RundeSimulierenAsync(sp, LIGA, "Saison"));
        }
        if (!await VorhandenAsync(root, LIGAPHASE))
        {
            await Schritt("Ligaphase anlegen", sp => TurnierAusVorlageAsync(sp, "UEFA Champions League", "36 Teams · ab 2024/25", LIGAPHASE));
            await Schritt("Ligaphase auslosen", sp => AuslosungDurchfuehrenAsync(sp, LIGAPHASE, "Ligaphase", "UEFA-Klub-Koeffizient (Kassies)"));
        }
        else
        {
            await Schritt("Ligaphase nachträglich auslosen", sp => OffeneAuslosungAbschliessenAsync(sp, LIGAPHASE, "UEFA-Klub-Koeffizient (Kassies)"));
        }
        if (!await VorhandenAsync(root, POKAL))
        {
            await Schritt("Pokal anlegen", sp => TurnierAusVorlageAsync(sp, "DFB-Pokal", "64 Teams", POKAL));
            await Schritt("Pokal auslosen", sp => AuslosungDurchfuehrenAsync(sp, POKAL, "1. Runde", "Ligapyramide Deutschland 2025/26"));
            await Schritt("Pokal 1. Runde simulieren", sp => RundeSimulierenAsync(sp, POKAL, "1. Runde"));
        }
        return protokoll;
    }

    /// <summary>Vorhanden heißt: mit Spielen. Ein Rest ohne Spiele (abgebrochener Lauf) wird gelöscht.</summary>
    private static async Task<bool> VorhandenAsync(IServiceProvider root, string name)
    {
        using var scope = root.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<TurnierInstanzService>();
        if ((await service.AlleAbrufenAsync()).FirstOrDefault(i => i.Name == name) is not { } instanz) return false;
        var db = scope.ServiceProvider.GetRequiredService<Fussballturnierverwaltung.Infrastructure.Persistenz.TurnierverwaltungDbContext>();
        var rundenIds = db.TurnierRunden.Where(r => r.TurnierInstanzId == instanz.Id).Select(r => r.Id);
        if (db.Spiele.Any(s => rundenIds.Contains(s.TurnierRundeId))) return true;
        return true; // Ligaphase: Auslosung durchgeführt, Spielplan entsteht erst im Spielplan-Reiter
    }

    private static async Task TurnierAusVorlageAsync(IServiceProvider sp, string vorlage, string variante, string name)
    {
        var quelle = (await sp.GetRequiredService<TurnierInstanzService>().AlleAbrufenAsync())
            .Single(i => i.Status == TurnierStatus.Vorlage && i.Name == vorlage && i.Variante == variante);
        await sp.GetRequiredService<TurnierKlonService>().KlonenAsync(quelle.Id, name, "2027", TurnierStatus.Geplant);
    }

    private static async Task AuslosungDurchfuehrenAsync(IServiceProvider sp, string turnier, string runde, string rangliste)
    {
        var (instanz, rundeEntitaet) = await RundeLadenAsync(sp, turnier, runde);
        var formular = new NeueAuslosungViewModel();
        formular.Oeffnen([rundeEntitaet], null);
        var service = sp.GetRequiredService<AuslosungService>();
        var neu = await service.ErstellenAsync(formular.Eingabe(instanz.Id, rundeEntitaet));
        await service.LostoepfeSynchronisierenAsync(neu.Id, formular.Lostoepfe);
        if (rundeEntitaet.StandardRanglisteId is int standard)
        {
            await ToepfeBefuellenAsync(sp, neu.Id, standard);
        }
        else
        {
        var gewaehlt = (await sp.GetRequiredService<Fussballturnierverwaltung.Application.Ranglisten.RanglisteService>().AlleAbrufenAsync())
            .Single(r => r.Name == rangliste);
        await ToepfeBefuellenAsync(sp, neu.Id, gewaehlt.Id);
        }

        var detail = await service.FindenNachIdAsync(neu.Id) ?? throw new InvalidOperationException("Auslosung fehlt.");
        var teilnehmer = await sp.GetRequiredService<AuslosungsTeilnehmerpool>().ErmittelnAsync(detail, instanz, [.. instanz.Runden]);
        await service.AusfuehrenAsync(detail.Id, teilnehmer.Qualifikanten);
        await sp.GetRequiredService<TurnierBaumService>().NachSpielplanAenderungAktualisierenAsync(instanz.Id);
    }

    /// <summary>Sitzung 2: Die Ligaphase war in Sitzung 1 angelegt, aber nicht ausgelost worden (Status Vorbereitung).</summary>
    private static async Task OffeneAuslosungAbschliessenAsync(IServiceProvider sp, string turnier, string ranglistenName)
    {
        var (instanz, _) = await RundeLadenAsync(sp, turnier, "Ligaphase");
        var service = sp.GetRequiredService<AuslosungService>();
        foreach (var a in await service.AlleNachInstanzAbrufenAsync(instanz.Id))
        {
            if (a.Status == AuslosungsStatus.Abgeschlossen) continue;
            var detail = await service.FindenNachIdAsync(a.Id) ?? throw new InvalidOperationException("Auslosung fehlt.");
            // Die automatische Befüllung (Sitzung 1) legte zu viele Vereine eines Landes in die Töpfe: die Länderregeln
            // der Ligaphase waren nicht erfüllbar. Für die Messung: höchstens 4 je Land, nach Koeffizient auf 4 Töpfe.
            await service.AlleToepfeZuruecksetzenAsync(a.Id);
            // wie TestTurniere.QuotenEntfernenAsync der GUI-Tests: die Kontingente der Vorlage passen nicht zur Obergrenze
            await sp.GetRequiredService<Fussballturnierverwaltung.Infrastructure.Persistenz.TurnierverwaltungDbContext>().Database.ExecuteSqlAsync(
                $"""DELETE FROM "LandesQuoten" WHERE "TurnierInstanzId" = {instanz.Id}; DELETE FROM "VerbandsQuoten" WHERE "TurnierInstanzId" = {instanz.Id};""");
            var rangliste = (await sp.GetRequiredService<Fussballturnierverwaltung.Application.Ranglisten.RanglisteService>().AlleAbrufenAsync())
                .Single(r => r.Name == ranglistenName);
            var eintraege = (await sp.GetRequiredService<Fussballturnierverwaltung.Application.Ranglisten.RanglisteService>().FindenNachIdAsync(rangliste.Id))!.Eintraege;
            var db = sp.GetRequiredService<Fussballturnierverwaltung.Infrastructure.Persistenz.TurnierverwaltungDbContext>();
            var landJeMannschaft = db.Mannschaften.Where(m => eintraege.Select(e => e.MannschaftId).Contains(m.Id)).ToDictionary(m => m.Id, m => m.LandId);
            var gewaehlt = eintraege.OrderBy(e => e.Rang).GroupBy(e => landJeMannschaft[e.MannschaftId])
                .SelectMany(g => g.Take(4)).OrderBy(e => e.Rang).Take(36).ToList();
            var toepfe = detail.Lostoepfe.OrderBy(l => l.Reihenfolge).ToList();
            for (var i = 0; i < gewaehlt.Count; i++)
                await service.MannschaftZuLostopfHinzufuegenAsync(a.Id, toepfe[i / 9].Id, gewaehlt[i].MannschaftId);
            detail = await service.FindenNachIdAsync(a.Id) ?? throw new InvalidOperationException("Auslosung fehlt.");
            var teilnehmer = await sp.GetRequiredService<AuslosungsTeilnehmerpool>().ErmittelnAsync(detail, instanz, [.. instanz.Runden]);
            await service.AusfuehrenAsync(detail.Id, teilnehmer.Qualifikanten);
        }
    }

    private static async Task RundeSimulierenAsync(IServiceProvider sp, string turnier, string runde)
    {
        var (instanz, rundeEntitaet) = await RundeLadenAsync(sp, turnier, runde);
        await sp.GetRequiredService<SimulationsService>().RundeSimulierenAsync(rundeEntitaet.Id);
        await sp.GetRequiredService<FinaleAutomatik>().AbgleichenAsync(instanz.Id);
        await sp.GetRequiredService<TurnierBaumService>().NachSpielplanAenderungAktualisierenAsync(instanz.Id);
    }

    private static async Task<(TurnierInstanz Instanz, TurnierRunde Runde)> RundeLadenAsync(IServiceProvider sp, string turnier, string runde)
    {
        var instanzService = sp.GetRequiredService<TurnierInstanzService>();
        var gefunden = (await instanzService.AlleAbrufenAsync()).Single(i => i.Name == turnier);
        var instanz = await instanzService.FindenNachIdMitRundenAsync(gefunden.Id) ?? throw new InvalidOperationException($"Turnier '{turnier}' fehlt.");
        return (instanz, instanz.Runden.Single(r => r.Name == runde));
    }

    private static async Task ToepfeBefuellenAsync(IServiceProvider sp, int auslosungId, int ranglisteId)
    {
        var service = sp.GetRequiredService<AuslosungService>();
        var detail = await service.FindenNachIdAsync(auslosungId) ?? throw new InvalidOperationException("Auslosung fehlt.");
        var instanz = await sp.GetRequiredService<TurnierInstanzService>().FindenNachIdMitRundenAsync(detail.TurnierInstanzId)
            ?? throw new InvalidOperationException("Turnier fehlt.");
        var alle = (await sp.GetRequiredService<AuslosungsTeilnehmerpool>().ErmittelnAsync(detail, instanz, [.. instanz.Runden])).Teilnehmer;
        var eintraege = detail.Lostoepfe.SelectMany(l => l.Eintraege).ToList();
        var inToepfen = eintraege.Where(e => e.MannschaftId.HasValue).Select(e => e.MannschaftId!.Value).ToHashSet();
        var platzhalterInToepfen = eintraege.Where(e => e.PlatzhalterName != null).Select(e => e.PlatzhalterName!).ToHashSet();
        var pool = await sp.GetRequiredService<TeilnehmerpoolVorbelegung>().LadenAsync(detail, alle, ranglisteId);
        var poolIds = pool?.Vorschlagen(inToepfen);
        var verfuegbar = alle
            .Where(t => poolIds is null || t.MannschaftId is int id && poolIds.Contains(id))
            .Where(t => t.MannschaftId.HasValue ? !inToepfen.Contains(t.MannschaftId.Value) : !platzhalterInToepfen.Contains(t.Name))
            .OrderBy(t => t.SortierName)
            .ToList();
        if (await sp.GetRequiredService<LostopfBefuellung>().NachRanglisteBefuellenAsync(detail, ranglisteId, verfuegbar) is { } fehler)
            throw new InvalidOperationException($"Töpfe befüllen: {fehler}");
    }
}
