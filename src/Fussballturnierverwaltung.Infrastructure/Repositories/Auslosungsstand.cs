using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

/// <summary>Eine Auslosung gilt mit Töpfen, Regeln und Ergebnissen als ein Stand (#656), wie die
/// <see cref="Turnierdefinition"/>: Jede Änderung stempelt die Auslosung (#660), und wer sie ändert, muss den letzten Stempel
/// gesehen haben. Gesehen ist, was der Kontext der Seite verfolgt.</summary>
internal static class Auslosungsstand
{
    /// <summary>Hält die Turniersperre für eine Änderung an der Auslosung.</summary>
    /// <exception cref="KonfliktException">Sie ist inzwischen fremd geändert oder gelöscht.</exception>
    public static async Task<IAsyncDisposable> AuslosungSperrenAsync(
        this TurnierverwaltungDbContext context, int auslosungId, CancellationToken ct)
    {
        var turnierId = await context.Auslosungen.Where(a => a.Id == auslosungId).Select(a => (int?)a.TurnierInstanzId)
            .FirstOrDefaultAsync(ct) ?? throw Geloescht();
        return await context.SperrenUndPruefenAsync(turnierId, async () =>
        {
            var gespeichert = await StandAsync(context.Auslosungen.Where(a => a.Id == auslosungId), ct) ?? throw Geloescht();
            var verfolgt = context.ChangeTracker.Entries<Auslosung>().FirstOrDefault(e => e.Entity.Id == auslosungId);
            if (verfolgt is not null && gespeichert.Am != verfolgt.Property(a => a.GeaendertAm).OriginalValue)
                throw gespeichert.AlsKonflikt();
            if (gespeichert.IstVorbelegung) await context.GesehenenStandVerlangenAsync(turnierId, ct);
        }, ct);
    }

    /// <summary>Hält die Turniersperre, um die Auslosung einer Runde anzulegen.</summary>
    /// <exception cref="KonfliktException">Die Runde hat inzwischen eine.</exception>
    public static Task<IAsyncDisposable> NeueAuslosungSperrenAsync(
        this TurnierverwaltungDbContext context, int turnierId, int rundeId, CancellationToken ct) =>
        context.SperrenUndPruefenAsync(turnierId, async () =>
        {
            if (await StandAsync(context.Auslosungen.Where(a => a.TurnierRundeId == rundeId), ct) is { } vorhanden)
                throw vorhanden.AlsKonflikt();
            // Auch eine inzwischen gelöschte Runde ist eine Änderung am Turnier.
            if (await context.TurnierRunden.Where(r => r.Id == rundeId).Select(r => (bool?)r.PaarungFestVorgegeben)
                    .FirstOrDefaultAsync(ct) is null or true)
                await context.GesehenenStandVerlangenAsync(turnierId, ct);
        }, ct);

    /// <param name="IstVorbelegung">Eine Vorbelegung gehört zur Definition und stempelt das Turnier mit. Beruhte sie auf einer
    /// veralteten, machte ihr Stempel die fremde Änderung unsichtbar.</param>
    private sealed record Stand(DateTime? Am, int? VonNummer, bool IstVorbelegung)
    {
        public KonfliktException AlsKonflikt() => new(new(Konfliktgegenstand.Auslosung) { VonNummer = VonNummer, Am = Am });
    }

    private static Task<Stand?> StandAsync(IQueryable<Auslosung> auslosung, CancellationToken ct) =>
        auslosung.Select(a => new Stand(a.GeaendertAm, a.GeaendertVonNummer, a.TurnierRunde.PaarungFestVorgegeben))
            .FirstOrDefaultAsync(ct);

    private static KonfliktException Geloescht() => new(new(Konfliktgegenstand.Auslosung, Geloescht: true));

    /// <summary>Bringt alles, was der Kontext von der Auslosung verfolgt, auf den Stand der Datenbank. Neue Teile holt erst die
    /// nächste Abfrage. Nur unter der Turniersperre: Sonst träfe ein alter Stempel auf neue Töpfe oder umgekehrt.</summary>
    public static async Task AuslosungAuffrischenAsync(this TurnierverwaltungDbContext context, int auslosungId, CancellationToken ct)
    {
        var toepfe = context.ChangeTracker.Entries<Lostopf>()
            .Where(t => t.Entity.AuslosungId == auslosungId).Select(t => t.Entity.Id).ToList();
        await context.AbgleichenAsync<LostopfEintrag>(e => toepfe.Contains(e.LostopfId), ct);
        await context.AbgleichenAsync<Lostopf>(t => t.AuslosungId == auslosungId, ct);
        await context.AbgleichenAsync<AuslosungsRegel>(r => r.AuslosungId == auslosungId, ct);
        await context.AbgleichenAsync<AuslosungsErgebnis>(e => e.AuslosungId == auslosungId, ct);
        await context.AbgleichenAsync<Auslosung>(a => a.Id == auslosungId, ct);
    }
}
