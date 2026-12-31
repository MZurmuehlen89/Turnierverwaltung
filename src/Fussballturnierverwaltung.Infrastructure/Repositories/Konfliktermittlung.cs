using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Domain.Entitaeten;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Npgsql;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

/// <summary>Macht aus einem gescheiterten Speichern eine <see cref="KonfliktAusnahme"/>, wenn eine Auslosung inzwischen
/// fremd geändert oder gelöscht wurde (#656). Zu jeder Änderung an ihren Teilen gehört der Stempel an der Auslosung (#660),
/// und der ist ihr Token.</summary>
internal static class Konfliktermittlung
{
    /// <summary>Vor dem Zurücknehmen der Änderungen aufrufen, danach gilt keine Auslosung mehr als geändert.</summary>
    public static List<EntityEntry<Auslosung>> GeaenderteAuslosungen(DbContext context) =>
        [.. context.ChangeTracker.Entries<Auslosung>().Where(e => e.State is EntityState.Modified or EntityState.Deleted)];

    /// <summary>Null, wenn das Scheitern einen anderen Grund hat. Fragt nur nach Fehlern, die aus fremden Änderungen
    /// entstehen können: Bei abgebrochener Verbindung überdeckte die Abfrage sonst die Ursache.</summary>
    public static async Task<KonfliktAusnahme?> ErmittelnAsync(
        IReadOnlyList<EntityEntry<Auslosung>> auslosungen, DbUpdateException fehler, CancellationToken ct)
    {
        // Eine gelöschte Auslosung zeigt sich auch am Fremdschlüssel eines neuen Teils.
        if (fehler is not DbUpdateConcurrencyException
            && fehler.InnerException is not PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
            return null;

        foreach (var auslosung in auslosungen)
        {
            var gespeichert = (Auslosung?)(await auslosung.GetDatabaseValuesAsync(ct))?.ToObject();
            if (gespeichert is null)
                return new KonfliktAusnahme(new(Konfliktgegenstand.Auslosung, Geloescht: true), fehler);
            if (gespeichert.GeaendertAm != auslosung.Property(a => a.GeaendertAm).OriginalValue)
                return new KonfliktAusnahme(Fremde(Konfliktgegenstand.Auslosung, gespeichert), fehler);
        }
        return null;
    }

    public static Konflikt Fremde(Konfliktgegenstand gegenstand, ProtokollierteEntitaet gespeichert) =>
        new(gegenstand) { VonNummer = gespeichert.GeaendertVonNummer, Am = gespeichert.GeaendertAm };
}
