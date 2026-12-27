using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

public class TurnierZugangRepository(TurnierverwaltungDbContext context)
    : GenericRepository<TurnierZugang>(context), ITurnierZugangRepository
{
    private const int MAX_VERSUCHE = 5;

    public async Task<IReadOnlyList<TurnierZugang>> AlleAsync(int? turnierInstanzId = null, CancellationToken ct = default)
        => await Context.TurnierZugaenge.AsNoTracking()
            .Where(z => turnierInstanzId == null || z.TurnierInstanzId == turnierInstanzId)
            .OrderBy(z => z.Bezeichnung).ThenBy(z => z.Id)
            .ToListAsync(ct);

    public Task<TurnierZugang?> FindenAsync(int id, CancellationToken ct = default)
        => Context.TurnierZugaenge.AsNoTracking().SingleOrDefaultAsync(z => z.Id == id, ct);

    public async Task<T?> AendernAsync<T>(int id, Func<TurnierZugang, T> aendern, CancellationToken ct = default)
    {
        T? ergebnis = default;
        await MitFrischemStandAsync(id, zugang => ergebnis = aendern(zugang), ct);
        return ergebnis;
    }

    public Task LoeschenAsync(int id, CancellationToken ct = default)
        => MitFrischemStandAsync(id, zugang => Context.TurnierZugaenge.Remove(zugang), ct);

    private async Task MitFrischemStandAsync(int id, Action<TurnierZugang> aendern, CancellationToken ct)
    {
        int versuch = 0;
        while (await FrischLadenAsync(id, ct) is { } zugang)
        {
            versuch++;
            try
            {
                await SpeichernOderVerwerfenAsync(() => aendern(zugang), ct);
                return;
            }
            catch (DbUpdateConcurrencyException) when (versuch < MAX_VERSUCHE)
            {
                // Ein anderer war schneller: mit dessen Stand noch einmal prüfen und ändern
            }
        }
    }

    private async Task<TurnierZugang?> FrischLadenAsync(int id, CancellationToken ct)
    {
        var zugang = await Context.TurnierZugaenge.FindAsync([id], ct);
        if (zugang is null) return null;
        await Context.Entry(zugang).ReloadAsync(ct);
        // Reload löst einen inzwischen gelöschten Datensatz aus dem Kontext
        return Context.Entry(zugang).State == EntityState.Detached ? null : zugang;
    }
}
