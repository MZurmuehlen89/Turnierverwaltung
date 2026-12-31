using System.Linq.Expressions;
using Fussballturnierverwaltung.Domain;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

internal static class Spaltenauffrischung
{
    /// <summary>Übernimmt alle Spalten in das verfolgte Objekt, sofern es keine eigenen offenen Änderungen hat. Das Objekt
    /// bleibt dasselbe.</summary>
    public static void StandUebernehmen<T>(this DbContext context, T verfolgt, T stand) where T : BasisEntitaet
    {
        // Entry() sucht Änderungen nur an diesem Objekt.
        var eintrag = context.Entry(verfolgt);
        if (eintrag.State != EntityState.Unchanged) return;
        eintrag.CurrentValues.SetValues(stand);
        // Ohne neue Originalwerte nähme „Unchanged“ die neuen Werte wieder zurück.
        eintrag.OriginalValues.SetValues(stand);
        eintrag.State = EntityState.Unchanged;
    }

    /// <summary>Bringt die verfolgten Objekte auf den Stand der Datenbank; fremd Gelöschtes verlässt den Kontext. Neue Zeilen
    /// holt erst die nächste Abfrage.</summary>
    public static async Task AbgleichenAsync<T>(
        this TurnierverwaltungDbContext context, Expression<Func<T, bool>> gehoertDazu, CancellationToken ct) where T : BasisEntitaet
    {
        var gehoert = gehoertDazu.Compile();
        var verfolgte = context.ChangeTracker.Entries<T>()
            .Where(e => e.State == EntityState.Unchanged && gehoert(e.Entity)).ToList();
        if (verfolgte.Count == 0) return;

        var stand = await context.Set<T>().AsNoTracking().Where(gehoertDazu).ToDictionaryAsync(e => e.Id, ct);
        foreach (var eintrag in verfolgte)
        {
            if (stand.TryGetValue(eintrag.Entity.Id, out var gespeichert)) context.StandUebernehmen(eintrag.Entity, gespeichert);
            else Vergessen(context, eintrag);
        }
    }

    /// <summary>Fremd Gelöschtes: samt allem, was daran hängt, aus dem Kontext und aus der Sammlung des Elternobjekts.</summary>
    private static void Vergessen(TurnierverwaltungDbContext context, EntityEntry eintrag)
    {
        var sammlungen =
            (from fremdschluessel in eintrag.Metadata.GetForeignKeys()
             where fremdschluessel is { PrincipalToDependent.IsCollection: true, DependentToPrincipal: not null }
             let elternteil = eintrag.Reference(fremdschluessel.DependentToPrincipal!.Name).CurrentValue
             where elternteil is not null
             select (Zugriff: fremdschluessel.PrincipalToDependent!.GetCollectionAccessor()!, Elternteil: elternteil)).ToList();

        KaskadeImKontext.AusKontextNehmen(context, (BasisEntitaet)eintrag.Entity);
        foreach (var (zugriff, elternteil) in sammlungen)
            zugriff.Remove(elternteil, eintrag.Entity);
    }
}
