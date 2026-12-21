using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

internal static class ErgebnisAuffrischung
{
    /// <summary>Vor jedem Laden von Ergebnissen aufrufen (#663): Kontexte leben lange, und andere Geräte ändern
    /// dieselbe Datenbank. Eine Abfrage überschreibt verfolgte Objekte nicht; hat ein anderes Gerät ein Ergebnis
    /// zurückgesetzt und neu eingetragen (oder Ereignisse ersetzt), bliebe die gelöschte Zeile im Kontext und das
    /// nächste Speichern scheiterte mit <see cref="DbUpdateConcurrencyException"/>. <paramref name="betroffen"/> muss
    /// zur folgenden Abfrage passen, sonst verlieren fremde Objekte ihr Ergebnis.</summary>
    public static void ErgebnisseVergessen(
        this TurnierverwaltungDbContext context, Func<Spiel, bool> betroffen, bool mitEreignissen = false)
    {
        var tracker = context.ChangeTracker;
        bool automatisch = tracker.AutoDetectChangesEnabled;
        tracker.AutoDetectChangesEnabled = false;
        try
        {
            var spiele = tracker.Entries<Spiel>().Select(e => e.Entity).Where(betroffen).ToList();
            if (spiele.Count == 0) return;
            var ids = spiele.Select(s => s.Id).ToHashSet();

            foreach (var eintrag in tracker.Entries<SpielErgebnis>()
                         .Where(e => e.State == EntityState.Unchanged && ids.Contains(e.Entity.SpielId)).ToList())
                eintrag.State = EntityState.Detached;
            foreach (var spiel in spiele)
                spiel.Ergebnis = null;

            if (!mitEreignissen) return;
            foreach (var eintrag in tracker.Entries<SpielEreignis>()
                         .Where(e => e.State == EntityState.Unchanged && ids.Contains(e.Entity.SpielId)).ToList())
                eintrag.State = EntityState.Detached;
            foreach (var spiel in spiele)
                spiel.Ereignisse.Clear();
        }
        finally { tracker.AutoDetectChangesEnabled = automatisch; }
    }
}
