using Fussballturnierverwaltung.Domain;
using Microsoft.EntityFrameworkCore;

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
}
