using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

public class AnmeldeprotokollRepository(TurnierverwaltungDbContext context)
    : GenericRepository<Anmeldeeintrag>(context), IAnmeldeprotokollRepository
{
    public Task HinzufuegenAsync(Anmeldeeintrag eintrag, CancellationToken ct = default)
        => SpeichernOderVerwerfenAsync(() => Context.Anmeldeprotokoll.Add(eintrag), ct);

    public async Task<IReadOnlyList<Anmeldeeintrag>> NeuesteAsync(int? vorId, int anzahl, CancellationToken ct = default)
        => await Context.Anmeldeprotokoll.AsNoTracking()
            .Where(e => vorId == null || e.Id < vorId)
            .OrderByDescending(e => e.Id).Take(anzahl).ToListAsync(ct);

    public async Task AelterLoeschenAsync(DateTime grenzeUtc, CancellationToken ct = default)
    {
        var alte = await Context.Anmeldeprotokoll.Where(e => e.ZeitUtc < grenzeUtc).ToListAsync(ct);
        await SpeichernOderVerwerfenAsync(() => Context.Anmeldeprotokoll.RemoveRange(alte), ct);
    }
}
