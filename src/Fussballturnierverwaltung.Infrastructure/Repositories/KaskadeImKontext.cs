using Fussballturnierverwaltung.Domain;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

/// <summary>Zieht im Kontext nach, was die Datenbank beim <c>ExecuteDelete</c> eines Objekts mitgelöscht hat (#740).</summary>
internal static class KaskadeImKontext
{
    /// <summary>Nimmt <paramref name="geloescht"/> und alle nachverfolgten Objekte, die über Pflichtverweise (auch über
    /// mehrere Stufen) daran hängen, aus dem Kontext: Ist das Ziel eines Pflichtverweises gelöscht, gibt es auch die
    /// Zeile nicht mehr. Bewusst kein <c>Remove</c>: Das läuft nach dem Commit und darf nicht mehr scheitern. Remove
    /// wirft aber „association severed“, wenn von einer Übergangsregel nur die Zielrunde geladen ist (Restrict).</summary>
    public static void AusKontextNehmen(TurnierverwaltungDbContext context, BasisEntitaet geloescht)
    {
        var eintraege = context.ChangeTracker.Entries().ToList();
        var geloeschte = new HashSet<(IEntityType Typ, int Id)> { Schluessel(context.Entry(geloescht)) };

        bool gewachsen;
        do
        {
            gewachsen = false;
            foreach (var eintrag in eintraege.Where(e => VerweistPflichtAuf(e, geloeschte)))
                gewachsen |= geloeschte.Add(Schluessel(eintrag));
        } while (gewachsen);

        foreach (var eintrag in eintraege.Where(e => geloeschte.Contains(Schluessel(e))))
            eintrag.State = EntityState.Detached;
    }

    private static (IEntityType Typ, int Id) Schluessel(EntityEntry eintrag)
        => (eintrag.Metadata, ((BasisEntitaet)eintrag.Entity).Id);

    private static bool VerweistPflichtAuf(EntityEntry eintrag, HashSet<(IEntityType Typ, int Id)> geloeschte)
        => eintrag.Metadata.GetForeignKeys().Any(f =>
            f.IsRequired
            && eintrag.Property(f.Properties[0]).CurrentValue is int id
            && geloeschte.Contains((f.PrincipalEntityType, id)));
}
