using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

public class SpielRepository(TurnierverwaltungDbContext context)
    : GenericRepository<Spiel>(context), ISpielRepository
{
    public async Task<IReadOnlyList<Spiel>> AlleNachRundeAsync(int turnierRundeId, CancellationToken ct = default)
    {
        await Context.SpieleAuffrischenAsync(s => s.TurnierRundeId == turnierRundeId, ct: ct);
        return await Context.Spiele
            .Include(s => s.HeimMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.AuswaertsMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.Ergebnis)
            .Where(s => s.TurnierRundeId == turnierRundeId)
            .OrderBy(s => s.Spieltag)
            .ThenBy(s => s.Spielnummer)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Spiel>> AlleNachInstanzAsync(int turnierInstanzId, CancellationToken ct = default)
    {
        await Context.SpieleAuffrischenAsync(s => s.TurnierInstanzId == turnierInstanzId, ct: ct);
        return await Context.Spiele
            .Include(s => s.HeimMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.AuswaertsMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.Ergebnis)
            .Include(s => s.TurnierRunde)
            .Where(s => s.TurnierInstanzId == turnierInstanzId)
            .OrderBy(s => s.TurnierRunde.Reihenfolge)
            .ThenBy(s => s.Spieltag)
            .ThenBy(s => s.Spielnummer)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Spiel>> AlleNachMannschaftAsync(
        int turnierInstanzId, int mannschaftId, CancellationToken ct = default)
    {
        await Context.SpieleAuffrischenAsync(s => s.TurnierInstanzId == turnierInstanzId
            && (s.HeimMannschaftId == mannschaftId || s.AuswaertsMannschaftId == mannschaftId), ct: ct);
        return await Context.Spiele
            .Include(s => s.HeimMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.AuswaertsMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.Ergebnis)
            .Include(s => s.TurnierRunde)
            .Where(s => s.TurnierInstanzId == turnierInstanzId
                        && (s.HeimMannschaftId == mannschaftId || s.AuswaertsMannschaftId == mannschaftId))
            .OrderBy(s => s.TurnierRunde.Reihenfolge)
            .ThenBy(s => s.Spieltag)
            .ThenBy(s => s.Spielnummer)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Mannschaft>> MannschaftenNachInstanzAsync(
        int turnierInstanzId, CancellationToken ct = default)
        => await Context.Mannschaften
            .Include(m => m.Land)
            .Where(m => Context.Spiele.Any(s => s.TurnierInstanzId == turnierInstanzId
                                                && (s.HeimMannschaftId == m.Id || s.AuswaertsMannschaftId == m.Id)))
            .OrderBy(m => m.Name)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Spiel>> EntscheidungsspieleNachRundeAsync(int turnierRundeId, CancellationToken ct = default)
    {
        await Context.SpieleAuffrischenAsync(s => s.TurnierRundeId == turnierRundeId && s.EntscheidetPlatz != null, ct: ct);
        return await Context.Spiele
            .Include(s => s.Ergebnis)
            .Where(s => s.TurnierRundeId == turnierRundeId && s.EntscheidetPlatz != null)
            .OrderBy(s => s.Spielnummer)
            .ToListAsync(ct);
    }

    public async Task SpieleLoeschenAsync(IReadOnlyCollection<int> spielIds, CancellationToken ct = default)
    {
        if (spielIds.Count == 0) return;

        await Context.SpieleAuffrischenAsync(s => spielIds.Contains(s.Id), mitEreignissen: true, ct);
        var spiele = await Context.Spiele
            .Include(s => s.Ergebnis)
            .Include(s => s.Ereignisse)
            .Where(s => spielIds.Contains(s.Id))
            .ToListAsync(ct);
        await SpeichernOderVerwerfenAsync(() => Context.Spiele.RemoveRange(spiele), ct);
    }

    public async Task<int> HoechsteSpielNummerAsync(int turnierInstanzId, CancellationToken ct = default)
    {
        var max = await Context.Spiele
            .Where(s => s.TurnierInstanzId == turnierInstanzId)
            .MaxAsync(s => (int?)s.Spielnummer, ct);
        return max ?? 0;
    }

    public async Task<int> NaechsteSpielNummerAsync(int turnierInstanzId, int turnierRundeId, int reihenfolge, CancellationToken ct = default)
    {
        var vorgaenger = await Context.Spiele
            .Where(s => s.TurnierInstanzId == turnierInstanzId
                     && s.TurnierRunde.Reihenfolge < reihenfolge)
            .CountAsync(ct);

        var dieseRunde = await Context.Spiele
            .CountAsync(s => s.TurnierRundeId == turnierRundeId, ct);

        return vorgaenger + dieseRunde + 1;
    }

    public Task HinzufuegenMehrfachAsync(IEnumerable<Spiel> spiele, CancellationToken ct = default)
        => SpeichernOderVerwerfenAsync(() => Context.Spiele.AddRange(spiele), ct);

    public async Task AlleNachRundeLoeschenAsync(int turnierRundeId, CancellationToken ct = default)
    {
        var gefunden = await Context.Spiele
            .Where(s => s.TurnierRundeId == turnierRundeId)
            .Select(s => new { s.Id, s.TurnierInstanzId })
            .ToListAsync(ct);
        if (gefunden.Count == 0) return;
        var spielIds = gefunden.Select(s => s.Id).ToHashSet();

        var knoten = await BaumKnotenMitSpielDerRundeAsync(turnierRundeId, ct);

        // Issue #320-Folgefund: Folgerunden-Spiele, die per Übergangsregel über HeimQuellSpielId/
        // AuswaertsQuellSpielId (Self-Referencing FK, NoAction) auf eines dieser Spiele verweisen, müssen
        // die Referenz zuerst verlieren — sonst schlägt das folgende Löschen mit einer SQL-FK-Verletzung
        // fehl (verifiziert an einem Alt-Turnier mit bereits generiertem, dieselben Spiele referenzierendem
        // Turnierbaum/Folgespielen).
        var abhaengigeSpiele = await Context.Spiele
            .Where(s => (s.HeimQuellSpielId != null && spielIds.Contains(s.HeimQuellSpielId.Value)) ||
                        (s.AuswaertsQuellSpielId != null && spielIds.Contains(s.AuswaertsQuellSpielId.Value)))
            .ToListAsync(ct);

        void VerweiseLoesen()
        {
            foreach (var k in knoten)
                k.SpielId = null;
            QuellverweiseLoesen(abhaengigeSpiele, spielIds);
        }

        if (!Context.Database.IsRelational())
        {
            // Der InMemory-Provider der Tests kennt weder ExecuteDelete noch Transaktionen.
            var spiele = await Context.Spiele.Where(s => s.TurnierRundeId == turnierRundeId).ToListAsync(ct);
            await SpeichernOderVerwerfenAsync(() =>
            {
                VerweiseLoesen();
                Context.Spiele.RemoveRange(spiele);
            }, ct);
            return;
        }

        // Eine Anweisung für die ganze Runde (#414): der SQL Server kompiliert jedes einzelne
        // "DELETE … WHERE Id = @p" auf dieser Tabelle bei jeder Ausführung neu (gemessen 6–8 ms je Spiel bei
        // unter 1 ms Ausführung, 144 Spiele der Ligaphase über 1 s). Ergebnisse und Ereignisse löscht die
        // Datenbank per Kaskade mit. ExecuteDelete läuft am Change-Tracker vorbei — die gelöschten Zeilen
        // müssen deshalb ausdrücklich aus dem Kontext (Stale-Bug, siehe #103).
        await InTransaktionSpeichernUndLoeschenAsync(
            gefunden[0].TurnierInstanzId,
            VerweiseLoesen,
            () => Context.Spiele.Where(s => s.TurnierRundeId == turnierRundeId).ExecuteDeleteAsync(ct),
            ct);
        AusKontextNehmen(spielIds);
    }

    private static void QuellverweiseLoesen(IEnumerable<Spiel> abhaengigeSpiele, HashSet<int> spielIds)
    {
        foreach (var abhaengiges in abhaengigeSpiele)
        {
            if (abhaengiges.HeimQuellSpielId.HasValue && spielIds.Contains(abhaengiges.HeimQuellSpielId.Value))
                abhaengiges.HeimQuellSpielId = null;
            if (abhaengiges.AuswaertsQuellSpielId.HasValue && spielIds.Contains(abhaengiges.AuswaertsQuellSpielId.Value))
                abhaengiges.AuswaertsQuellSpielId = null;
        }
    }

    /// <summary>Die Turnierbaum-Knoten der Spiele dieser Runde. Ihr Verweis (TurnierBaumKnoten.SpielId, FK NoAction)
    /// muss gelöst sein, bevor die Spiele gelöscht werden.</summary>
    private Task<List<TurnierBaumKnoten>> BaumKnotenMitSpielDerRundeAsync(int turnierRundeId, CancellationToken ct)
        // Bewusst geladen statt per ExecuteUpdateAsync gelöst (umgeht den Change-Tracker) - falls ein betroffener
        // TurnierBaumKnoten im selben Scope bereits geladen/getrackt ist (z.B. durch die Turnierbaum-Aktualisierung
        // im selben Request), würde die In-Memory-Instanz sonst nicht aktualisiert (Stale-Bug, siehe #103).
        => Context.TurnierBaumKnotenMenge
            .Where(k => k.SpielId != null && k.Spiel!.TurnierRundeId == turnierRundeId)
            .ToListAsync(ct);

    /// <summary>Nimmt in der Datenbank bereits gelöschte Spiele samt Ergebnissen und Ereignissen aus dem
    /// Kontext. Ein erneutes Laden genügt dafür nicht: eine Abfrage liefert die gelöschten Zeilen nur nicht
    /// mehr, die verfolgten Objekte blieben aber im Kontext — als Treffer für <c>FindAsync</c>, in den
    /// Spiele-Sammlungen von Runde und Turnier und als Fehlerquelle beim nächsten Speichern.</summary>
    public void AusKontextNehmen(IReadOnlySet<int> spielIds)
    {
        // Entries() löst sonst je Aufruf eine Änderungssuche über den ganzen Kontext aus.
        var tracker = Context.ChangeTracker;
        bool automatisch = tracker.AutoDetectChangesEnabled;
        tracker.AutoDetectChangesEnabled = false;
        try
        {
            foreach (var eintrag in tracker.Entries<SpielErgebnis>().Where(e => spielIds.Contains(e.Entity.SpielId)).ToList())
                eintrag.State = EntityState.Detached;
            foreach (var eintrag in tracker.Entries<SpielEreignis>().Where(e => spielIds.Contains(e.Entity.SpielId)).ToList())
                eintrag.State = EntityState.Detached;

            foreach (var eintrag in tracker.Entries<Spiel>().Where(e => spielIds.Contains(e.Entity.Id)).ToList())
            {
                // Beim Herausnehmen räumt EF die Sammlungen der verbleibenden Objekte nicht selbst auf.
                var spiel = eintrag.Entity;
                spiel.TurnierRunde?.Spiele.Remove(spiel);
                spiel.TurnierInstanz?.Spiele.Remove(spiel);
                eintrag.State = EntityState.Detached;
            }
        }
        finally { tracker.AutoDetectChangesEnabled = automatisch; }
    }

    public async Task<Spiel?> FindenNachIdMitErgebnisAsync(int id, CancellationToken ct = default)
    {
        await Context.SpieleAuffrischenAsync(s => s.Id == id, ct: ct);
        return await Context.Spiele
            .Include(s => s.HeimMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.AuswaertsMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.Ergebnis)
            .FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task ErgebnisSetzenAsync(
        int spielId, SpielErgebnis ergebnis, IReadOnlyCollection<SpielEreignis> ereignisse,
        IReadOnlyCollection<int> zurueckzusetzendeSpielIds, CancellationToken ct = default)
    {
        await Context.SpieleAuffrischenAsync(s => s.Id == spielId, mitEreignissen: true, ct);
        var spiel = await Context.Spiele
            .Include(s => s.Ergebnis)
            .Include(s => s.Ereignisse)
            .FirstOrDefaultAsync(s => s.Id == spielId, ct);
        if (spiel is null) return;
        var zurueckzusetzende = await MitErgebnisLadenAsync(zurueckzusetzendeSpielIds, ct);

        await SpeichernOderVerwerfenAsync(() =>
        {
            foreach (var anderes in zurueckzusetzende)
                ErgebnisEntfernen(anderes);
            ergebnis.SpielId = spielId;
            ErgebnisUebernehmen(spiel, ergebnis);
            Context.SpielEreignisse.RemoveRange(spiel.Ereignisse);
            foreach (var ereignis in ereignisse)
                ereignis.SpielId = spielId;
            Context.SpielEreignisse.AddRange(ereignisse);
            StatusSetzen(spiel, SpielStatus.Abgeschlossen);
        }, ct);
    }

    /// <summary>Ändert eine vorhandene Ergebniszeile, statt sie zu ersetzen (#663): Andere Geräte halten sie unter
    /// ihrer Id.</summary>
    private void ErgebnisUebernehmen(Spiel spiel, SpielErgebnis ergebnis)
    {
        if (spiel.Ergebnis is not { } vorhanden)
        {
            Context.SpielErgebnisse.Add(ergebnis);
            return;
        }
        ergebnis.Id = vorhanden.Id;
        Context.Entry(vorhanden).CurrentValues.SetValues(ergebnis);
    }

    /// <summary>Schreibt den Status auch dann, wenn er dem verfolgten Wert gleicht (#663): Zwischen Laden und
    /// Speichern kann ein anderes Gerät das Spiel geändert haben.</summary>
    private void StatusSetzen(Spiel spiel, SpielStatus status)
    {
        spiel.Status = status;
        Context.Entry(spiel).Property(s => s.Status).IsModified = true;
    }

    private async Task MitHinspielAuffrischenAsync(int id, CancellationToken ct)
    {
        var hinspielId = await Context.Spiele.Where(s => s.Id == id).Select(s => s.HinspielId).FirstOrDefaultAsync(ct);
        await Context.SpieleAuffrischenAsync(s => s.Id == id || s.Id == hinspielId, ct: ct);
    }

    public Task ErgebnisLoeschenAsync(int spielId, CancellationToken ct = default)
        => ErgebnisseLoeschenAsync([spielId], ct);

    public async Task ErgebnisseLoeschenAsync(IReadOnlyCollection<int> spielIds, CancellationToken ct = default)
    {
        var spiele = await MitErgebnisLadenAsync(spielIds, ct);
        if (spiele.Count == 0) return;

        await SpeichernOderVerwerfenAsync(() =>
        {
            foreach (var spiel in spiele)
                ErgebnisEntfernen(spiel);
        }, ct);
    }

    private async Task<List<Spiel>> MitErgebnisLadenAsync(IReadOnlyCollection<int> spielIds, CancellationToken ct)
    {
        if (spielIds.Count == 0) return [];

        await Context.SpieleAuffrischenAsync(s => spielIds.Contains(s.Id), mitEreignissen: true, ct);
        return await Context.Spiele
            .Include(s => s.Ergebnis)
            .Include(s => s.Ereignisse)
            .Where(s => spielIds.Contains(s.Id) && s.Ergebnis != null)
            .ToListAsync(ct);
    }

    private void ErgebnisEntfernen(Spiel spiel)
    {
        if (spiel.Ergebnis is not null)
            Context.SpielErgebnisse.Remove(spiel.Ergebnis);
        if (spiel.Ereignisse.Count > 0)
            Context.SpielEreignisse.RemoveRange(spiel.Ereignisse);
        StatusSetzen(spiel, SpielStatus.Geplant);
    }

    public async Task<Spiel?> FindenNachIdFuerSimulationAsync(int id, CancellationToken ct = default)
    {
        await MitHinspielAuffrischenAsync(id, ct);
        var spiel = await Context.Spiele
            .Include(s => s.HeimMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.AuswaertsMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.Ergebnis)
            .Include(s => s.TurnierRunde)
                .ThenInclude(r => r.Regelwerk)
                    .ThenInclude(rw => rw!.Entscheidungsverfahren.OrderBy(e => e.Reihenfolge))
            .Include(s => s.Hinspiel)
                .ThenInclude(h => h!.Ergebnis)
            .FirstOrDefaultAsync(s => s.Id == id, ct);

        // AD-026: Runde ohne eigenes Regelwerk fällt auf das Standard-Regelwerk der Instanz zurück — nur dann
        // nachladen (ein Include wäre ein Inner Join und würde Spiele ohne geladene Instanz verschlucken).
        if (spiel?.TurnierRunde is { RegelwerkId: null } runde)
            await Context.Entry(runde).Reference(r => r.TurnierInstanz).Query()
                .Include(i => i.StandardRegelwerk)
                    .ThenInclude(rw => rw!.Entscheidungsverfahren)
                .LoadAsync(ct);

        return spiel;
    }

    public async Task<Spiel?> FindenNachIdMitRundeUndHinspielAsync(int id, CancellationToken ct = default)
    {
        await MitHinspielAuffrischenAsync(id, ct);
        return await Context.Spiele
            .Include(s => s.HeimMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.AuswaertsMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.Ergebnis)
            .Include(s => s.TurnierRunde)
            .Include(s => s.Hinspiel)
                .ThenInclude(h => h!.Ergebnis)
            .FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task<IReadOnlyList<Spiel>> AlleNachRundeFuerTabelleAsync(int turnierRundeId, CancellationToken ct = default)
    {
        // #831: Ohne Verfolgung kommt immer der Stand der Datenbank (kein Auffrischen nötig), und verfolgte Spiele
        // anderer Leser behalten ihre Ereignisse. Die Karten als eigene Abfrage: deutlich schneller als ein Include.
        var spiele = await Context.Spiele.AsNoTrackingWithIdentityResolution()
            .Include(s => s.HeimMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.AuswaertsMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(s => s.Ergebnis)
            .Where(s => s.TurnierRundeId == turnierRundeId)
            .OrderBy(s => s.Spieltag)
            .ThenBy(s => s.Spielnummer)
            .ToListAsync(ct);
        await KartenAnhaengenAsync(turnierRundeId, spiele, ct);
        return spiele;
    }

    private async Task KartenAnhaengenAsync(int turnierRundeId, List<Spiel> spiele, CancellationToken ct)
    {
        var karten = (await Context.SpielEreignisse.AsNoTracking()
            .Where(e => e.Spiel.TurnierRundeId == turnierRundeId
                && EreignisArtErweiterungen.Kartenarten.Contains(e.EreignisArt))
            .ToListAsync(ct)).ToLookup(e => e.SpielId);
        foreach (var spiel in spiele)
            spiel.Ereignisse = [.. karten[spiel.Id]];
    }

    public async Task<IReadOnlyList<Spiel>> AlleNachInstanzMitEreignissenAsync(int turnierInstanzId, CancellationToken ct = default)
    {
        await Context.SpieleAuffrischenAsync(s => s.TurnierInstanzId == turnierInstanzId, mitEreignissen: true, ct);
        return await Context.Spiele
            .Include(s => s.TurnierRunde)
            .Include(s => s.HeimMannschaft)
                .ThenInclude(m => m!.Land)
                    .ThenInclude(l => l.Verband)
            .Include(s => s.AuswaertsMannschaft)
                .ThenInclude(m => m!.Land)
                    .ThenInclude(l => l.Verband)
            .Include(s => s.Ergebnis)
            .Include(s => s.Ereignisse)
            .Where(s => s.TurnierInstanzId == turnierInstanzId)
            .OrderBy(s => s.TurnierRunde.Reihenfolge)
            .ThenBy(s => s.Spieltag)
            .ThenBy(s => s.Spielnummer)
            .AsSplitQuery()
            .ToListAsync(ct);
    }

    public async Task<Spiel?> FindenNachIdMitEreignissenAsync(int id, CancellationToken ct = default)
    {
        await Context.SpieleAuffrischenAsync(s => s.Id == id, mitEreignissen: true, ct);
        return await Context.Spiele
            // Issue #341: Turnier/Runde für die Kontextzeile, Verband für den Untertitel im Spielkopf
            .Include(s => s.TurnierInstanz)
            .Include(s => s.TurnierRunde)
            .Include(s => s.HeimMannschaft)
                .ThenInclude(m => m!.Land)
                    .ThenInclude(l => l.Verband)
            .Include(s => s.AuswaertsMannschaft)
                .ThenInclude(m => m!.Land)
                    .ThenInclude(l => l.Verband)
            .Include(s => s.Ergebnis)
            .Include(s => s.Ereignisse.OrderBy(e => e.Minute))
            .FirstOrDefaultAsync(s => s.Id == id, ct);
    }

    public async Task PlatzhalterKorrigierenAsync(IReadOnlyCollection<PlatzhalterKorrektur> korrekturen, CancellationToken ct = default)
    {
        if (korrekturen.Count == 0) return;

        // Kein ExecuteUpdateAsync: das umgeht den Change-Tracker, wodurch bereits im selben
        // (scope-langlebigen) DbContext geladene Spiel-Instanzen veraltet bleiben und bei
        // erneutem Laden per Identity-Resolution zurueckgegeben werden (sichtbar erst nach
        // Neustart der App).
        // Aufgefrischt, weil EF sonst eine Korrektur auslässt, die dem veralteten Wert im Kontext gleicht (#656).
        var spielIds = korrekturen.Select(k => k.SpielId).ToHashSet();
        await Context.SpieleAuffrischenAsync(s => spielIds.Contains(s.Id), ct: ct);
        var spiele = await Context.Spiele
            .Include(s => s.Ergebnis)
            .Where(s => spielIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, ct);

        await SpeichernOderVerwerfenAsync(() =>
        {
            foreach (var korrektur in korrekturen)
            {
                if (!spiele.TryGetValue(korrektur.SpielId, out var spiel)) continue;

                spiel.HeimMannschaftId         = korrektur.HeimMannschaftId;
                spiel.HeimPlatzhalterName      = korrektur.HeimMannschaftId is null ? korrektur.HeimPlatzhalterName : null;
                spiel.AuswaertsMannschaftId    = korrektur.AuswaertsMannschaftId;
                spiel.AuswaertsPlatzhalterName = korrektur.AuswaertsMannschaftId is null ? korrektur.AuswaertsPlatzhalterName : null;
            }
        }, ct);
    }

    public async Task AktualisierenMehrfachAsync(IReadOnlyCollection<Spiel> spiele, CancellationToken ct = default)
    {
        if (spiele.Count == 0) return;

        // Bereits verfolgte Spiele nicht per Update() anfassen: das schriebe alle Spalten statt nur der geänderten
        // (gemessen: 16 Spiele 137 ms statt rund 40 ms).
        await SpeichernOderVerwerfenAsync(() =>
        {
            foreach (var spiel in spiele)
                if (Context.Entry(spiel).State == EntityState.Detached)
                    Context.Spiele.Update(spiel);
        }, ct);
    }

    public async Task<IReadOnlyList<int>> TurnierInstanzIdsAsync(IReadOnlyList<int> spielIds, CancellationToken ct = default)
        => await Context.Spiele
            .Where(s => spielIds.Contains(s.Id))
            .Select(s => s.TurnierRunde.TurnierInstanzId)
            .Distinct()
            .ToListAsync(ct);
}
