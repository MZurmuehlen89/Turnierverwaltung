using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

public class TurnierBaumRepository(TurnierverwaltungDbContext context)
    : GenericRepository<TurnierBaum>(context), ITurnierBaumRepository
{
    public async Task<TurnierBaum?> FindenNachInstanzAsync(int turnierInstanzId, CancellationToken ct = default)
        => await Context.TurnierBaeume
            .FirstOrDefaultAsync(b => b.TurnierInstanzId == turnierInstanzId, ct);

    public async Task<TurnierBaum?> FindenNachInstanzMitKnotenAsync(int turnierInstanzId, CancellationToken ct = default)
    {
        var imBaum = (await Context.TurnierBaumKnotenMenge
            .Where(k => k.TurnierBaum.TurnierInstanzId == turnierInstanzId && k.SpielId != null)
            .Select(k => k.SpielId!.Value)
            .ToListAsync(ct)).ToHashSet();
        await Context.SpieleAuffrischenAsync(s => imBaum.Contains(s.Id), ct: ct);
        return await Context.TurnierBaeume
            // Platzhalter-Knoten haben kein Spiel: Ihre Nummer („AF7“) folgt allein aus der Anlagereihenfolge (#468).
            .Include(b => b.Knoten.OrderBy(k => k.Runde).ThenBy(k => k.Id))
                .ThenInclude(k => k.Spiel)
                    .ThenInclude(s => s!.HeimMannschaft)
                        .ThenInclude(m => m!.Land)
            .Include(b => b.Knoten)
                .ThenInclude(k => k.Spiel)
                    .ThenInclude(s => s!.AuswaertsMannschaft)
                        .ThenInclude(m => m!.Land)
            .Include(b => b.Knoten)
                .ThenInclude(k => k.Spiel)
                    .ThenInclude(s => s!.Ergebnis)
            .FirstOrDefaultAsync(b => b.TurnierInstanzId == turnierInstanzId, ct);
    }

    public async Task<TurnierBaum?> FindenNachInstanzMitAufbauAsync(int turnierInstanzId, CancellationToken ct = default)
        => await Context.TurnierBaeume
            .Include(b => b.Knoten)
            .FirstOrDefaultAsync(b => b.TurnierInstanzId == turnierInstanzId, ct);

    public Task KnotenSpeichernAsync(IEnumerable<TurnierBaumKnoten> knoten, CancellationToken ct = default)
        => SpeichernOderVerwerfenAsync(() => Context.TurnierBaumKnotenMenge.AddRange(knoten), ct);

    public Task VerknuepfungenAktualisierenAsync(
        TurnierBaum baum, IEnumerable<TurnierBaumKnoten> knoten, CancellationToken ct = default)
        => SpeichernOderVerwerfenAsync(() =>
        {
            // Knoten-Verknüpfungen aktualisieren
            Context.TurnierBaumKnotenMenge.UpdateRange(knoten);
            // Wurzelknoten am Baum setzen
            Context.TurnierBaeume.Update(baum);
        }, ct);

    public async Task LoeschenMitKnotenAsync(int turnierBaumId, CancellationToken ct = default)
    {
        var baum = await Context.TurnierBaeume
            .Include(b => b.Knoten)
            .FirstOrDefaultAsync(b => b.Id == turnierBaumId, ct);

        if (baum is null) return;

        if (!Context.Database.IsRelational())
        {
            // Der InMemory-Provider der Tests kennt weder ExecuteDelete noch Transaktionen.
            await SpeichernOderVerwerfenAsync(() =>
            {
                TurnierBaumLoeschung.VerweiseLoesen(baum);
                Context.TurnierBaumKnotenMenge.RemoveRange(baum.Knoten);
                Context.TurnierBaeume.Remove(baum);
            }, ct);
            return;
        }

        await InTransaktionSpeichernUndLoeschenAsync(
            baum.TurnierInstanzId,
            () => TurnierBaumLoeschung.VerweiseLoesen(baum),
            () => TurnierBaumLoeschung.ZeilenLoeschenAsync(Context, baum.Id, ct),
            ct);
        TurnierBaumLoeschung.AusKontextNehmen(Context, baum);
    }
}
