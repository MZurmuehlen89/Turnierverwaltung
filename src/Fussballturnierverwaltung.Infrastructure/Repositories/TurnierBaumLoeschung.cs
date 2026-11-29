using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

/// <summary>Die Schritte zum Löschen eines Turnierbaums, beim Baum allein und beim ganzen Turnier (#740). Die zirkulären
/// Verweise müssen zuerst weg, dann die Knoten, dann der Baum.</summary>
internal static class TurnierBaumLoeschung
{
    public static void VerweiseLoesen(TurnierBaum baum)
    {
        baum.WurzelKnotenId = null;
        foreach (var knoten in baum.Knoten)
        {
            knoten.ElternKnotenId      = null;
            knoten.LinkerKindKnotenId  = null;
            knoten.RechterKindKnotenId = null;
        }
    }

    /// <summary>Eine Anweisung für alle Knoten (#390): der SQL Server kompilierte jedes einzelne
    /// "DELETE … WHERE Id = @p" auf dieser Tabelle bei jeder Ausführung neu (gemessen rund 95–125 ms für 23 Knoten
    /// gegenüber 3–9 ms für ebenso viele Einfügungen, dasselbe Muster wie bei Spielen in #414).</summary>
    public static async Task ZeilenLoeschenAsync(TurnierverwaltungDbContext context, int baumId, CancellationToken ct)
    {
        await context.TurnierBaumKnotenMenge.Where(k => k.TurnierBaumId == baumId).ExecuteDeleteAsync(ct);
        await context.TurnierBaeume.Where(b => b.Id == baumId).ExecuteDeleteAsync(ct);
    }

    /// <summary>ExecuteDelete läuft am Change-Tracker vorbei — Knoten und Baum müssen deshalb nach dem Commit
    /// ausdrücklich aus dem Kontext (Stale-Bug, siehe #103).</summary>
    public static void AusKontextNehmen(TurnierverwaltungDbContext context, TurnierBaum baum)
    {
        foreach (var knoten in baum.Knoten)
            context.Entry(knoten).State = EntityState.Detached;
        baum.Knoten.Clear();
        context.Entry(baum).State = EntityState.Detached;
    }
}
