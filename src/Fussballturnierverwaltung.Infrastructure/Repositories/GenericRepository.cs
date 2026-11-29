using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Domain;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

public class GenericRepository<T>(TurnierverwaltungDbContext context) : IRepository<T>
    where T : BasisEntitaet
{
    protected readonly TurnierverwaltungDbContext Context = context;

    public async Task<T?> FindenNachIdAsync(int id, CancellationToken ct = default)
        => await Context.Set<T>().FindAsync([id], ct);

    public virtual async Task<IReadOnlyList<T>> AlleFindenAsync(CancellationToken ct = default)
        => await Context.Set<T>().ToListAsync(ct);

    public Task HinzufuegenAsync(T entitaet, CancellationToken ct = default)
        => SpeichernOderVerwerfenAsync(() => Context.Set<T>().Add(entitaet), ct);

    public Task AktualisierenAsync(T entitaet, CancellationToken ct = default)
        => SpeichernOderVerwerfenAsync(() => Context.Set<T>().Update(entitaet), ct);

    public virtual Task LoeschenAsync(T entitaet, CancellationToken ct = default)
        => SpeichernOderVerwerfenAsync(() => Context.Set<T>().Remove(entitaet), ct);

    /// <summary>Wendet die Änderung an und speichert. Scheitert das, werden alle offenen Änderungen im Kontext
    /// zurückgenommen und die Ausnahme geht unverändert weiter.</summary>
    private async Task SpeichernOderVerwerfenAsync(Action aendern, CancellationToken ct)
    {
        // Die Änderung gehört mit in den try: Sind abhängige Datensätze geladen, lehnt EF ein Restrict beim Remove schon hier ab.
        try
        {
            aendern();
            await Context.SaveChangesAsync(ct);
        }
        catch
        {
            // Ohne Rücknahme bliebe die Änderung im (je Seite gemeinsamen) Kontext stehen: Ein gelöschter Datensatz
            // ließe jedes folgende Speichern erneut scheitern (#559), eine geänderte oder neue Entität würde vom
            // nächsten erfolgreichen Speichern mitgeschrieben (#713).
            AenderungenVerwerfen();
            throw;
        }
    }

    private void AenderungenVerwerfen()
    {
        foreach (var eintrag in Context.ChangeTracker.Entries().ToList())
        {
            if (eintrag.State == EntityState.Added)
            {
                eintrag.State = EntityState.Detached;
            }
            else if (eintrag.State is EntityState.Modified or EntityState.Deleted)
            {
                var warGeloescht = eintrag.State == EntityState.Deleted;
                eintrag.CurrentValues.SetValues(eintrag.OriginalValues);
                // Beim direkten Wechsel Deleted → Unchanged füllt EF die Sammlung des Elternobjekts nicht wieder auf,
                // auch nicht beim Neuladen; erst der Umweg über Detached stellt die Beziehung wieder her (#713).
                // Nicht bei Einträgen mit geladenen abhängigen Datensätzen: Ihr Lösen wirft („association severed“)
                // und überdeckte die ursprüngliche Ausnahme (#559, Verband mit geladenen Ländern).
                if (warGeloescht && !HatGeladeneAbhaengige(eintrag)) eintrag.State = EntityState.Detached;
                eintrag.State = EntityState.Unchanged;
            }
        }
    }

    private static bool HatGeladeneAbhaengige(EntityEntry eintrag)
        => eintrag.Collections.Any(c => c.CurrentValue?.Cast<object>().Any() == true);
}
