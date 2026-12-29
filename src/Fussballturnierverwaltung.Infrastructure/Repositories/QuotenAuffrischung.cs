using System.Linq.Expressions;
using Fussballturnierverwaltung.Domain;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

internal static class QuotenAuffrischung
{
    /// <summary>Für verfolgte Zeilen liefert eine Abfrage die alten Werte: Die Seite zeigte eine fremd geänderte Anzahl
    /// nicht und schriebe die alte beim nächsten Speichern zurück (#866). Die Objekte bleiben dieselben.</summary>
    public static async Task QuotenAuffrischenAsync<T>(
        this DbContext context, IReadOnlyCollection<T> verfolgte, Expression<Func<T, bool>> filter, CancellationToken ct)
        where T : BasisEntitaet
    {
        var stand = await context.Set<T>().AsNoTracking().Where(filter).ToDictionaryAsync(q => q.Id, ct);
        foreach (var quote in verfolgte)
        {
            if (!stand.TryGetValue(quote.Id, out var frisch)) continue;

            var eintrag = context.Entry(quote);
            eintrag.OriginalValues.SetValues(frisch);
            eintrag.CurrentValues.SetValues(frisch);
        }
    }
}
