using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

public class AuslosungRepository(TurnierverwaltungDbContext context)
    : GenericRepository<Auslosung>(context), IAuslosungRepository
{
    public async Task<IReadOnlyList<Auslosung>> AlleNachInstanzAsync(int turnierInstanzId, CancellationToken ct = default)
        // Unverfolgt: Die Liste zeigt immer den gespeicherten Stand, und gesehen ist nur, was im Detail geladen wurde (#656).
        => await Context.Auslosungen.AsNoTracking()
            .Include(a => a.TurnierRunde)
            .Where(a => a.TurnierInstanzId == turnierInstanzId)
            .OrderBy(a => a.TurnierRunde.Reihenfolge)
            .ThenBy(a => a.Name)
            .ToListAsync(ct);

    public Task<IAsyncDisposable> StandSperrenAsync(int auslosungId, CancellationToken ct = default) =>
        Context.AuslosungSperrenAsync(auslosungId, ct);

    public Task<IAsyncDisposable> NeuanlageSperrenAsync(int turnierInstanzId, int turnierRundeId, CancellationToken ct = default) =>
        Context.NeueAuslosungSperrenAsync(turnierInstanzId, turnierRundeId, ct);

    public async Task<Auslosung?> FrischLadenAsync(int id, CancellationToken ct = default)
    {
        if (await Context.Auslosungen.Where(a => a.Id == id).Select(a => (int?)a.TurnierInstanzId).FirstOrDefaultAsync(ct)
            is not { } turnierId) return null;
        await using var sperre = await Context.TurnierSperrenAsync(turnierId, ct);
        await Context.AuslosungAuffrischenAsync(id, ct);
        return await FindenNachIdMitDetailsAsync(id, ct);
    }

    public Task<Auslosung?> FindenNachIdMitDetailsAsync(int id, CancellationToken ct = default)
        => MitDetails(Context.Auslosungen).FirstOrDefaultAsync(a => a.Id == id, ct);

    private static IQueryable<Auslosung> MitDetails(IQueryable<Auslosung> auslosungen)
        => auslosungen
            .Include(a => a.TurnierRunde)
            .Include(a => a.Lostoepfe.OrderBy(l => l.Reihenfolge))
                .ThenInclude(l => l.Eintraege)
                    .ThenInclude(e => e.Mannschaft)
                        // Platzhalter-Einträge haben keine Mannschaft; EF übersetzt den Ausdruck nur (#516)
                        .ThenInclude(m => m!.Land)
            .Include(a => a.Regeln)
            // Innerhalb einer Gruppe ist die Id die Position (GruppenSpielplan) bzw. die Schlüsselzahl (Liga, #621).
            .Include(a => a.Ergebnisse.OrderBy(e => e.PaarungsNummer).ThenBy(e => e.Id))
                .ThenInclude(e => e.HeimMannschaft)
                    .ThenInclude(m => m!.Land)
            .Include(a => a.Ergebnisse)
                .ThenInclude(e => e.AuswaertsMannschaft)
                    .ThenInclude(m => m!.Land)
            .AsSplitQuery();

    public async Task<GruppenkopfKandidaten> GruppenkopfKandidatenAsync(int turnierInstanzId, CancellationToken ct = default)
    {
        var gastgeberIds = await Context.TurnierGastgeber
            .Where(g => g.TurnierInstanzId == turnierInstanzId)
            .OrderBy(g => g.Id)
            .Select(g => g.MannschaftId)
            .ToListAsync(ct);
        var titelverteidigerIds = await Context.TurnierTitelverteidiger
            .Where(t => t.TurnierInstanzId == turnierInstanzId)
            .OrderBy(t => t.Id)
            .Select(t => t.MannschaftId)
            .ToListAsync(ct);
        var ids = gastgeberIds.Concat(titelverteidigerIds).ToList();
        var namen = await Context.Mannschaften
            .Where(m => ids.Contains(m.Id))
            .ToDictionaryAsync(m => m.Id, m => m.Name, ct);
        return new GruppenkopfKandidaten(gastgeberIds, titelverteidigerIds, namen);
    }

    public async Task<Auslosung?> FindenAbgeschlosseneNachRundeAsync(
        int turnierInstanzId, int turnierRundeId, CancellationToken ct = default)
    {
        var trefferId = await AbgeschlosseneIdAsync(turnierInstanzId, turnierRundeId, ct);
        // Unverfolgt: Die Kaskade rechnet auch mit Auslosungen, die ein anderes Gerät inzwischen geändert hat (#656).
        return trefferId is null
            ? null
            : await MitDetails(Context.Auslosungen.AsNoTrackingWithIdentityResolution())
                .FirstOrDefaultAsync(a => a.Id == trefferId.Value, ct);
    }

    public async Task<IReadOnlyList<Mannschaft>?> AusgeloesteMannschaftenAsync(
        int turnierInstanzId, int turnierRundeId, CancellationToken ct = default)
    {
        var trefferId = await AbgeschlosseneIdAsync(turnierInstanzId, turnierRundeId, ct);
        if (trefferId is null) return null;

        var ergebnisse = await Context.AuslosungsErgebnisse
            .Where(e => e.AuslosungId == trefferId.Value)
            .Include(e => e.HeimMannschaft)
                .ThenInclude(m => m!.Land)
            .Include(e => e.AuswaertsMannschaft)
                .ThenInclude(m => m!.Land)
            .ToListAsync(ct);

        return [.. ergebnisse
            .SelectMany(e => new[] { e.HeimMannschaft, e.AuswaertsMannschaft })
            .OfType<Mannschaft>()
            .DistinctBy(m => m.Id)];
    }

    private Task<int?> AbgeschlosseneIdAsync(int turnierInstanzId, int turnierRundeId, CancellationToken ct) =>
        Context.Auslosungen
            .Where(a => a.TurnierInstanzId == turnierInstanzId
                     && a.TurnierRundeId == turnierRundeId
                     && a.Status == AuslosungsStatus.Abgeschlossen)
            .OrderByDescending(a => a.Id)
            .Select(a => (int?)a.Id)
            .FirstOrDefaultAsync(ct);

    public async Task ErgebnisseSetzenUndAbschliessenAsync(
        int auslosungId,
        IReadOnlyList<AuslosungsErgebnis> ergebnisse,
        CancellationToken ct = default)
    {
        var auslosung = await Context.Auslosungen
            .Include(a => a.Ergebnisse)
            .FirstOrDefaultAsync(a => a.Id == auslosungId, ct);

        if (auslosung is null) return;

        await SpeichernOderVerwerfenAsync(() =>
        {
            Context.AuslosungsErgebnisse.RemoveRange(auslosung.Ergebnisse);

            foreach (var e in ergebnisse)
            {
                e.AuslosungId = auslosungId;
                Context.AuslosungsErgebnisse.Add(e);
            }

            auslosung.Status = AuslosungsStatus.Abgeschlossen;
        }, ct);
    }

    public async Task ErgebnisseLoeschenUndZuruecksetzenAsync(int auslosungId, CancellationToken ct = default)
    {
        var auslosung = await Context.Auslosungen
            .Include(a => a.Ergebnisse)
            .FirstOrDefaultAsync(a => a.Id == auslosungId, ct);

        if (auslosung is null) return;

        await SpeichernOderVerwerfenAsync(() =>
        {
            Context.AuslosungsErgebnisse.RemoveRange(auslosung.Ergebnisse);
            auslosung.Status = AuslosungsStatus.Vorbereitung;
        }, ct);
    }
}
