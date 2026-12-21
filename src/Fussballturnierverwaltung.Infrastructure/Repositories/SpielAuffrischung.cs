using System.Linq.Expressions;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

internal static class SpielAuffrischung
{
    /// <summary>Vor jedem Laden von Spielen mit Ergebnis aufrufen (#663, #803): Kontexte leben lange, und andere
    /// Geräte ändern dieselbe Datenbank, eine Abfrage überschreibt verfolgte Objekte aber nicht. Die Spalten der
    /// Spiele (Status, Mannschaften, …) werden übernommen, sofern das Spiel keine eigenen offenen Änderungen hat.
    /// Ergebnis (und Ereignisse) werden vergessen: Hat ein anderes Gerät ein Ergebnis zurückgesetzt und neu
    /// eingetragen, bliebe sonst die gelöschte Zeile im Kontext und das nächste Speichern scheiterte mit
    /// <see cref="DbUpdateConcurrencyException"/>. <paramref name="betroffen"/> muss zur folgenden Abfrage passen,
    /// sonst verlieren fremde Objekte ihr Ergebnis.</summary>
    public static async Task SpieleAuffrischenAsync(
        this TurnierverwaltungDbContext context, Expression<Func<Spiel, bool>> betroffen,
        bool mitEreignissen = false, CancellationToken ct = default)
    {
        // Vorgemerkte neue Spiele haben in PostgreSQL noch die Id 0 und nichts aufzufrischen.
        var verfolgt = OhneAenderungssuche(context, () => context.ChangeTracker.Entries<Spiel>()
            .Where(e => e.State != EntityState.Added).Select(e => e.Entity).ToDictionary(s => s.Id));
        if (verfolgt.Count == 0) return;

        var gespeichert = await context.Spiele.AsNoTracking().Where(betroffen).ToListAsync(ct);
        var spalten = context.Model.FindEntityType(typeof(Spiel))!.GetProperties().Where(p => !p.IsShadowProperty()).ToList();
        var spiele = new List<Spiel>();
        foreach (var stand in gespeichert)
        {
            if (!verfolgt.TryGetValue(stand.Id, out var spiel)) continue;
            // Nur abweichende Spiele anfassen: die Arbeit über Entry() verdoppelte sonst die Ladezeit einer Liga.
            if (spalten.Any(p => !Equals(p.GetGetter().GetClrValue(spiel), p.GetGetter().GetClrValue(stand))))
                SpaltenUebernehmen(context, spiel, stand);
            spiele.Add(spiel);
        }

        OhneAenderungssuche(context, () => ErgebnisseVergessen(context, spiele, mitEreignissen));
    }

    private static void SpaltenUebernehmen(TurnierverwaltungDbContext context, Spiel spiel, Spiel stand)
    {
        // Entry() sucht Änderungen nur an diesem Spiel.
        var eintrag = context.Entry(spiel);
        if (eintrag.State != EntityState.Unchanged) return;
        eintrag.CurrentValues.SetValues(stand);
        // Ohne neue Originalwerte nähme „Unchanged“ die neuen Werte wieder zurück.
        eintrag.OriginalValues.SetValues(stand);
        eintrag.State = EntityState.Unchanged;
    }

    private static int ErgebnisseVergessen(
        TurnierverwaltungDbContext context, List<Spiel> spiele, bool mitEreignissen)
    {
        var tracker = context.ChangeTracker;
        var ids = spiele.Select(s => s.Id).ToHashSet();

        foreach (var eintrag in tracker.Entries<SpielErgebnis>()
                     .Where(e => e.State == EntityState.Unchanged && ids.Contains(e.Entity.SpielId)).ToList())
            eintrag.State = EntityState.Detached;
        foreach (var spiel in spiele)
            spiel.Ergebnis = null;

        if (!mitEreignissen) return spiele.Count;
        foreach (var eintrag in tracker.Entries<SpielEreignis>()
                     .Where(e => e.State == EntityState.Unchanged && ids.Contains(e.Entity.SpielId)).ToList())
            eintrag.State = EntityState.Detached;
        foreach (var spiel in spiele)
            spiel.Ereignisse.Clear();
        return spiele.Count;
    }

    /// <summary><c>Entries()</c> sucht sonst je Aufruf Änderungen im ganzen Kontext.</summary>
    private static T OhneAenderungssuche<T>(TurnierverwaltungDbContext context, Func<T> aktion)
    {
        var tracker = context.ChangeTracker;
        bool automatisch = tracker.AutoDetectChangesEnabled;
        tracker.AutoDetectChangesEnabled = false;
        try { return aktion(); }
        finally { tracker.AutoDetectChangesEnabled = automatisch; }
    }
}
