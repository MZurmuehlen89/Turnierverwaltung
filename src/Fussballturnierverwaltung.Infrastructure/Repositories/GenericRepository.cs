using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Domain;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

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

    public virtual Task AktualisierenAsync(T entitaet, CancellationToken ct = default)
        => SpeichernOderVerwerfenAsync(() => Context.Set<T>().Update(entitaet), ct);

    public virtual Task LoeschenAsync(T entitaet, CancellationToken ct = default)
        => SpeichernOderVerwerfenAsync(() => Context.Set<T>().Remove(entitaet), ct);

    /// <summary>Wendet die Änderung an und speichert. Scheitert das, werden alle offenen Änderungen im Kontext
    /// zurückgenommen und die Ausnahme geht unverändert weiter; nur eine fremde Änderung derselben Auslosung wird zur
    /// <see cref="Application.Konflikte.KonfliktAusnahme"/> (#656). Alle Repository-Methoden speichern hierüber (#739);
    /// ihre Abfragen laufen vorher, damit nur die Änderung selbst im try steht.</summary>
    protected async Task SpeichernOderVerwerfenAsync(Action aendern, CancellationToken ct)
    {
        // Die Änderung gehört mit in den try: Sind abhängige Datensätze geladen, lehnt EF ein Restrict beim Remove schon hier ab.
        try
        {
            aendern();
            await Context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            var auslosungen = Konfliktermittlung.GeaenderteAuslosungen(Context);
            AenderungenVerwerfen();
            if (await Konfliktermittlung.ErmittelnAsync(auslosungen, ex, ct) is { } konflikt) throw konflikt;
            throw;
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

    /// <summary>Ändert und speichert, führt danach <paramref name="loeschen"/> (<c>ExecuteDelete</c>) aus — alles in
    /// einer Transaktion (#740). Scheitert ein Schritt, ist die Datenbank unverändert und der Kontext zurückgenommen.
    /// Die per <c>ExecuteDelete</c> gelöschten Objekte nimmt der Aufrufer danach aus dem Kontext, nicht schon in
    /// <paramref name="loeschen"/>: Nach einem Rollback gibt es sie noch.</summary>
    /// <param name="turnierId">Das Turnier, zu dem alles Gelöschte gehört (#659); null nur, wo ohnehin allein der
    /// App-Administrator löscht.</param>
    protected async Task InTransaktionSpeichernUndLoeschenAsync(
        int? turnierId, Action aendern, Func<Task> loeschen, CancellationToken ct)
    {
        await using var transaktion = await Context.Database.BeginTransactionAsync(ct);
        try
        {
            aendern();
            // Die Einträge behalten bis zum Commit ihre Originalwerte. Sonst gälten sie nach einem Rollback als
            // gespeichert, und die Rücknahme ließe sie stehen.
            await Context.SaveChangesAsync(acceptAllChangesOnSuccess: false, ct);
            Context.LoeschtInTurnier = turnierId;
            await loeschen();
            // Nicht abbrechbar: Nach einem Abbruch mitten im Commit wäre offen, ob er gilt.
            await transaktion.CommitAsync(CancellationToken.None);
        }
        catch
        {
            AenderungenVerwerfen();
            throw;
        }
        finally
        {
            Context.LoeschtInTurnier = null;
        }
        Context.ChangeTracker.AcceptAllChanges();
    }

    private void AenderungenVerwerfen()
    {
        // Nur einmal lesen: Entries() sucht bei jedem Aufruf im ganzen Kontext nach Änderungen. Je gelöschtem Objekt
        // aufgerufen, dauerte die Rücknahme bei 80 Spielen mit je 30 Ereignissen über 7 s (#739).
        var eintraege = Context.ChangeTracker.Entries().ToList();
        var geloeschte = eintraege.Where(e => e.State == EntityState.Deleted).ToList();

        foreach (var eintrag in eintraege.Where(e => e.State == EntityState.Added))
            eintrag.State = EntityState.Detached;

        foreach (var eintrag in eintraege.Where(e => e.State is EntityState.Modified or EntityState.Deleted))
            eintrag.CurrentValues.SetValues(eintrag.OriginalValues);

        foreach (var eintrag in eintraege.Where(e => e.State == EntityState.Modified))
            eintrag.State = EntityState.Unchanged;

        GeloeschteWiederherstellen(geloeschte, FremdschluesselZiele(eintraege));
    }

    /// <summary>Beim direkten Wechsel Deleted → Unchanged füllt EF die Sammlung des Elternobjekts nicht wieder auf,
    /// auch nicht beim Neuladen; erst der Umweg über Detached stellt die Beziehung wieder her (#713). Nicht bei
    /// Einträgen mit geladenen abhängigen Datensätzen: Ihr Lösen wirft („association severed“) und überdeckte die
    /// ursprüngliche Ausnahme (#559, Verband mit geladenen Ländern).</summary>
    private static void GeloeschteWiederherstellen(
        IEnumerable<EntityEntry> geloeschte, HashSet<(IEntityType Typ, int Id)> fremdschluesselZiele)
    {
        foreach (var eintrag in geloeschte)
        {
            if (!fremdschluesselZiele.Contains((eintrag.Metadata, ((BasisEntitaet)eintrag.Entity).Id)))
                eintrag.State = EntityState.Detached;
            eintrag.State = EntityState.Unchanged;
        }
    }

    /// <summary>Alle Objekte, auf die ein nachverfolgter Eintrag per Fremdschlüssel zeigt — auch ohne Sammlung am
    /// Elternobjekt. Jede Entität ist eine <see cref="BasisEntitaet"/>, jeder Fremdschlüssel zeigt auf deren Id.</summary>
    private static HashSet<(IEntityType Typ, int Id)> FremdschluesselZiele(IEnumerable<EntityEntry> eintraege)
        => [.. from eintrag in eintraege
               where eintrag.State != EntityState.Detached
               from fremdschluessel in eintrag.Metadata.GetForeignKeys()
               let id = eintrag.Property(fremdschluessel.Properties[0]).CurrentValue as int?
               where id is not null
               select (fremdschluessel.PrincipalEntityType, id.Value)];
}
