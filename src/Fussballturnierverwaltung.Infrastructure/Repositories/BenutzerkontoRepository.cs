using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

public class BenutzerkontoRepository(TurnierverwaltungDbContext context)
    : GenericRepository<Benutzerkonto>(context), IBenutzerkontoRepository
{
    private const int MAX_VERSUCHE = 5;

    public async Task<IReadOnlyList<Benutzerkonto>> AlleAsync(CancellationToken ct = default)
        => await Context.Benutzerkonten.AsNoTracking().OrderBy(k => k.Name).ThenBy(k => k.Id).ToListAsync(ct);

    public Task<Benutzerkonto?> FindenAsync(int id, CancellationToken ct = default)
        => Context.Benutzerkonten.AsNoTracking().SingleOrDefaultAsync(k => k.Id == id, ct);

    public async Task<T?> AendernAsync<T>(int id, Func<Benutzerkonto, T> aendern, CancellationToken ct = default)
    {
        T? ergebnis = default;
        await MitFrischemStandAsync(id, konto => ergebnis = aendern(konto), ct);
        return ergebnis;
    }

    public async Task<IReadOnlySet<int>> ZugeordneteAsync(CancellationToken ct = default)
        => await Context.Turnierzuordnungen.Select(z => z.BenutzerkontoId).Distinct().ToHashSetAsync(ct);

    public Task LoeschenAsync(int id, Action<bool> pruefen, CancellationToken ct = default)
    {
        bool zugeordnet = false;
        List<Anmeldeeintrag> protokoll = [];
        return MitFrischemStandAsync(id, konto =>
        {
            pruefen(zugeordnet);
            Context.Benutzerkonten.Remove(konto);
            protokoll.ForEach(e => e.Anonymisieren());
        },
            // Frisch geladen: Eine gemerkte, anderswo schon entfernte Zuordnung ließe das Löschen immer wieder scheitern
            ct, async () =>
            {
                zugeordnet = (await Context.FrischeZuordnungenAsync(z => z.BenutzerkontoId == id, ct)).Count > 0;
                protokoll = await ProtokollAsync(id, ct);
            });
    }

    public async Task<bool> AendernOhneTurniereAsync(int id, Action<Benutzerkonto> aendern, CancellationToken ct = default)
    {
        bool gefunden = false;
        List<Turnierzuordnung> zuordnungen = [];
        List<Anmeldeeintrag> protokoll = [];
        await MitFrischemStandAsync(id, konto =>
        {
            gefunden = true;
            aendern(konto);
            Context.RemoveRange(zuordnungen);
            protokoll.ForEach(e => e.Anonymisieren());
        }, ct, async () =>
        {
            zuordnungen = await Context.FrischeZuordnungenAsync(z => z.BenutzerkontoId == id, ct);
            protokoll = await ProtokollAsync(id, ct);
        });
        return gefunden;
    }

    private Task<List<Anmeldeeintrag>> ProtokollAsync(int benutzerId, CancellationToken ct)
        => Context.Anmeldeprotokoll.Where(e => e.BenutzerNummer == benutzerId).ToListAsync(ct);

    private async Task MitFrischemStandAsync(
        int id, Action<Benutzerkonto> aendern, CancellationToken ct, Func<Task>? vorbereiten = null)
    {
        int versuch = 0;
        while (await FrischLadenAsync(id, ct) is { } konto)
        {
            versuch++;
            if (vorbereiten is not null) await vorbereiten();
            try
            {
                await SpeichernOderVerwerfenAsync(() => aendern(konto), ct);
                return;
            }
            catch (DbUpdateConcurrencyException) when (versuch < MAX_VERSUCHE)
            {
                // Ein anderer war schneller: mit dessen Stand noch einmal prüfen und ändern
            }
        }
    }

    private async Task<Benutzerkonto?> FrischLadenAsync(int id, CancellationToken ct)
    {
        var konto = await Context.Benutzerkonten.FindAsync([id], ct);
        if (konto is null) return null;
        await Context.Entry(konto).ReloadAsync(ct);
        // Reload löst einen inzwischen gelöschten Datensatz aus dem Kontext
        return Context.Entry(konto).State == EntityState.Detached ? null : konto;
    }
}
