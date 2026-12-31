using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

/// <summary>Kopf, Runden, Übergänge und Quoten gelten als ein Stand (#656): Jede Änderung stempelt das Turnier (#660), und
/// wer speichert, muss den letzten Stempel gesehen haben. Gesehen ist, was der Kontext der Seite verfolgt. Kein
/// Concurrency-Token, denn das Speichern besteht aus mehreren Schritten und soll vor dem ersten scheitern.</summary>
internal static class Turnierdefinition
{
    /// <summary>Hält die Turniersperre für eine Änderung an der Definition. Wirft <see cref="KonfliktException"/>, wenn sie
    /// inzwischen fremd geändert oder gelöscht ist.</summary>
    public static Task<IAsyncDisposable> DefinitionSperrenAsync(
        this TurnierverwaltungDbContext context, int turnierId, CancellationToken ct) =>
        context.SperrenUndPruefenAsync(turnierId, () => context.GesehenenStandVerlangenAsync(turnierId, ct), ct);

    /// <summary>Hält die Turniersperre, sofern die Prüfung darunter nichts einzuwenden hat.</summary>
    public static async Task<IAsyncDisposable> SperrenUndPruefenAsync(
        this TurnierverwaltungDbContext context, int turnierId, Func<Task> pruefen, CancellationToken ct)
    {
        var sperre = await context.TurnierSperrenAsync(turnierId, ct);
        try
        {
            await pruefen();
            return sperre;
        }
        catch
        {
            await sperre.DisposeAsync();
            throw;
        }
    }

    /// <summary>Nur unter der Turniersperre: Wirft <see cref="KonfliktException"/>, wenn das verfolgte Turnier veraltet ist.</summary>
    public static async Task GesehenenStandVerlangenAsync(
        this TurnierverwaltungDbContext context, int turnierId, CancellationToken ct)
    {
        if (Verfolgt(context, turnierId) is not { } turnier) return;

        var gespeichert = await context.TurnierInstanzen.AsNoTracking().Where(t => t.Id == turnierId)
            .Select(t => new { t.GeaendertAm, t.GeaendertVonNummer }).FirstOrDefaultAsync(ct);
        if (gespeichert is null)
            throw new KonfliktException(new(Konfliktgegenstand.Turnier, Geloescht: true));
        if (gespeichert.GeaendertAm != turnier.Property(t => t.GeaendertAm).OriginalValue)
            throw new KonfliktException(new(Konfliktgegenstand.Turnier)
            {
                VonNummer = gespeichert.GeaendertVonNummer, Am = gespeichert.GeaendertAm
            });
    }

    private static EntityEntry<TurnierInstanz>? Verfolgt(TurnierverwaltungDbContext context, int turnierId) =>
        context.ChangeTracker.Entries<TurnierInstanz>().FirstOrDefault(e => e.Entity.Id == turnierId);

    // ── Auffrischen ───────────────────────────────────────────────────────────

    /// <summary>Bringt alles, was der Kontext von der Definition verfolgt, auf den Stand der Datenbank; eine Abfrage allein
    /// lieferte die alten Werte. Immer alles zusammen: Mit neuem Stempel, aber alten Runden überschriebe das nächste
    /// Speichern die fremden. <c>false</c>, wenn es das Turnier nicht mehr gibt.</summary>
    public static async Task<bool> DefinitionAuffrischenAsync(
        this TurnierverwaltungDbContext context, int turnierId, CancellationToken ct)
    {
        // Schreibt gerade ein anderes Gerät, läse man sonst den alten Stempel zu neuen Runden oder umgekehrt.
        await using var sperre = await context.TurnierSperrenAsync(turnierId, ct);
        var stand = await context.TurnierInstanzen.AsNoTracking().FirstOrDefaultAsync(t => t.Id == turnierId, ct);
        if (stand is null) return false;
        if (Verfolgt(context, turnierId) is { } turnier) context.StandUebernehmen(turnier.Entity, stand);

        await context.AbgleichenAsync<VerbandsQuote>(q => q.TurnierInstanzId == turnierId, ct);
        await context.AbgleichenAsync<LandesQuote>(q => q.TurnierInstanzId == turnierId, ct);
        await context.AbgleichenAsync<TurnierGastgeber>(g => g.TurnierInstanzId == turnierId, ct);
        await context.AbgleichenAsync<TurnierTitelverteidiger>(t => t.TurnierInstanzId == turnierId, ct);

        foreach (var auslosung in context.ChangeTracker.Entries<Auslosung>()
                     .Where(a => a.Entity.TurnierInstanzId == turnierId).Select(a => a.Entity.Id).ToList())
            await context.AuslosungAuffrischenAsync(auslosung, ct);

        var runden = context.ChangeTracker.Entries<TurnierRunde>()
            .Where(r => r.Entity.TurnierInstanzId == turnierId).Select(r => r.Entity.Id).ToList();
        await context.AbgleichenAsync<Uebergangsregel>(u => runden.Contains(u.QuellRundeId), ct);
        await context.AbgleichenAsync<TabellenBereich>(b => runden.Contains(b.TurnierRundeId), ct);
        await context.AbgleichenAsync<TurnierRunde>(r => r.TurnierInstanzId == turnierId, ct);
        return true;
    }

    // ── Eigene Stempel ────────────────────────────────────────────────────────

    /// <summary>Für Teile, die das Turnier mitstempeln, ohne zur Definition zu zählen (Turnierteam): Der eigene Stempel
    /// machte sonst aus einem veralteten Turnier im Kontext ein aktuelles, und die fremde Änderung ginge unter. Vergleich und
    /// Speichern laufen unter der Turniersperre, sonst bliebe eine Änderung dazwischen unbemerkt.</summary>
    public static async Task OhneVerdeckenAsync(
        this TurnierverwaltungDbContext context, IReadOnlyCollection<int> turniere, Func<Task> speichern, CancellationToken ct)
    {
        var verfolgte = context.ChangeTracker.Entries<TurnierInstanz>().Where(e => turniere.Contains(e.Entity.Id)).ToList();
        var sperren = new Stack<IAsyncDisposable>();
        try
        {
            // Immer in derselben Reihenfolge, sonst warteten zwei Geräte aufeinander
            foreach (var id in verfolgte.Select(e => e.Entity.Id).Order())
                sperren.Push(await context.TurnierSperrenAsync(id, ct));
            await VeraltetesErhaltenAsync(context, verfolgte, speichern, ct);
        }
        finally
        {
            while (sperren.TryPop(out var sperre)) await sperre.DisposeAsync();
        }
    }

    private static async Task VeraltetesErhaltenAsync(
        TurnierverwaltungDbContext context, List<EntityEntry<TurnierInstanz>> verfolgte, Func<Task> speichern, CancellationToken ct)
    {
        var ids = verfolgte.Select(e => e.Entity.Id).ToList();
        var gespeichert = ids.Count == 0 ? [] : await context.TurnierInstanzen.AsNoTracking()
            .Where(t => ids.Contains(t.Id)).ToDictionaryAsync(t => t.Id, t => t.GeaendertAm, ct);
        var veraltete = verfolgte.Select(e => (e.Entity.Id, Stempel: e.Property(t => t.GeaendertAm)))
            .Where(v => gespeichert.GetValueOrDefault(v.Id) != v.Stempel.OriginalValue)
            .Select(v => (v.Stempel, Gesehen: v.Stempel.OriginalValue)).ToList();

        await speichern();

        foreach (var (stempel, gesehen) in veraltete)
        {
            (stempel.OriginalValue, stempel.CurrentValue) = (gesehen, gesehen);
            stempel.IsModified = false;
        }
    }
}
