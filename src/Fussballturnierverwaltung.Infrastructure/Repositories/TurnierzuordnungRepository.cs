using System.Linq.Expressions;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

/// <summary>Turnierteams (#847). Alle Listen sind Projektionen: Ein Turnier trägt sein Logo, und in der App und im
/// Web-Server ändern sich die Zuordnungen gleichzeitig.</summary>
public class TurnierzuordnungRepository(TurnierverwaltungDbContext context)
    : GenericRepository<Turnierzuordnung>(context), ITurnierzuordnungRepository
{
    public async Task<IReadOnlyList<Teammitglied>> TeamAsync(int turnierId, CancellationToken ct = default)
        => await Context.Turnierzuordnungen.Where(z => z.TurnierInstanzId == turnierId)
            .OrderBy(z => z.Benutzerkonto.Name).ThenBy(z => z.BenutzerkontoId)
            .Select(z => new Teammitglied(z.BenutzerkontoId, z.Benutzerkonto.Name, z.Benutzerkonto.Deaktiviert, z.Gruppe))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<BenutzerTurnier>> TurniereAsync(int benutzerId, CancellationToken ct = default)
        => await Context.Turnierzuordnungen.Where(z => z.BenutzerkontoId == benutzerId)
            .OrderBy(z => z.TurnierInstanz.Name).ThenBy(z => z.TurnierInstanz.SaisonOderJahr).ThenBy(z => z.TurnierInstanzId)
            .Select(z => new BenutzerTurnier(z.TurnierInstanzId, z.TurnierInstanz.Name, z.TurnierInstanz.SaisonOderJahr, z.Gruppe))
            .ToListAsync(ct);

    public async Task<Turnierzugang> ZugangAsync(int benutzerId, CancellationToken ct = default)
        => new(await Context.Turnierzuordnungen
            .Where(z => z.BenutzerkontoId == benutzerId && z.TurnierInstanz.Status != TurnierStatus.Vorlage)
            .ToDictionaryAsync(z => z.TurnierInstanzId, z => z.Gruppe, ct),
            await Context.TurnierInstanzen
                .Where(t => t.FuerAlleSichtbar && t.Status != TurnierStatus.Vorlage)
                .Select(t => t.Id).ToListAsync(ct));

    public async Task<IReadOnlyList<WaehlbarerBenutzer>> WaehlbareBenutzerAsync(int turnierId, CancellationToken ct = default)
        => await Context.Benutzerkonten
            .Where(k => !k.Deaktiviert
                && !Context.Turnierzuordnungen.Any(z => z.BenutzerkontoId == k.Id && z.TurnierInstanzId == turnierId))
            .OrderBy(k => k.Name).ThenBy(k => k.Id)
            .Select(k => new WaehlbarerBenutzer(k.Id, k.Name))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<WaehlbaresTurnier>> WaehlbareTurniereAsync(int benutzerId, CancellationToken ct = default)
        => await Context.TurnierInstanzen
            .Where(t => t.Status != TurnierStatus.Vorlage
                && !Context.Turnierzuordnungen.Any(z => z.TurnierInstanzId == t.Id && z.BenutzerkontoId == benutzerId))
            .OrderBy(t => t.Name).ThenBy(t => t.SaisonOderJahr).ThenBy(t => t.Id)
            .Select(t => new WaehlbaresTurnier(t.Id, t.Name, t.SaisonOderJahr))
            .ToListAsync(ct);

    public async Task SetzenAsync(IReadOnlyCollection<int> benutzerIds, IReadOnlyCollection<int> turnierIds,
        Benutzergruppe gruppe, CancellationToken ct = default)
    {
        try
        {
            await SetzenVersuchenAsync(benutzerIds, turnierIds, gruppe, ct);
        }
        catch (DbUpdateException)
        {
            // Ein anderer hat dieselbe Zuordnung gerade angelegt oder entfernt: mit dem neuen Stand noch einmal
            try
            {
                await SetzenVersuchenAsync(benutzerIds, turnierIds, gruppe, ct);
            }
            catch (DbUpdateException ex)
            {
                throw new InvalidOperationException(
                    "Die Zuordnung ließ sich nicht speichern. Vielleicht gibt es den Benutzer oder das Turnier nicht mehr.", ex);
            }
        }
    }

    public async Task EntfernenAsync(int benutzerId, int turnierId, CancellationToken ct = default)
    {
        var zuordnungen = await Context.FrischeZuordnungenAsync(
            z => z.BenutzerkontoId == benutzerId && z.TurnierInstanzId == turnierId, ct);
        try
        {
            await SpeichernOderVerwerfenAsync(() => Context.RemoveRange(zuordnungen), ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Ein anderer hat sie im selben Augenblick entfernt, das Ziel ist erreicht
        }
    }

    private async Task SetzenVersuchenAsync(IReadOnlyCollection<int> benutzerIds, IReadOnlyCollection<int> turnierIds,
        Benutzergruppe gruppe, CancellationToken ct)
    {
        var vorhandene = (await Context.FrischeZuordnungenAsync(
                z => benutzerIds.Contains(z.BenutzerkontoId) && turnierIds.Contains(z.TurnierInstanzId), ct))
            .ToDictionary(z => (z.BenutzerkontoId, z.TurnierInstanzId));
        await SpeichernOderVerwerfenAsync(() =>
        {
            foreach (var paar in benutzerIds.Distinct().SelectMany(b => turnierIds.Distinct().Select(t => (b, t))))
            {
                if (vorhandene.TryGetValue(paar, out var zuordnung)) zuordnung.Gruppe = gruppe;
                else Context.Add(new Turnierzuordnung { BenutzerkontoId = paar.b, TurnierInstanzId = paar.t, Gruppe = gruppe });
            }
        }, ct);
    }
}

internal static class ZuordnungenImKontext
{
    /// <summary>Lädt Zuordnungen nachverfolgt mit dem Stand der Datenbank. Ohne das Lösen der gemerkten lieferte EF deren
    /// alte Werte, und eine Änderung zurück auf den alten Wert ginge verloren. Festgehalten wird keine: Nach außen gehen
    /// nur Projektionen.</summary>
    public static Task<List<Turnierzuordnung>> FrischeZuordnungenAsync(
        this TurnierverwaltungDbContext context, Expression<Func<Turnierzuordnung, bool>> filter, CancellationToken ct)
    {
        foreach (var eintrag in context.ChangeTracker.Entries<Turnierzuordnung>().ToList())
            eintrag.State = EntityState.Detached;
        return context.Turnierzuordnungen.Where(filter).ToListAsync(ct);
    }
}
