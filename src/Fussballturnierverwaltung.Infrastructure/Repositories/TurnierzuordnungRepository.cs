using Fussballturnierverwaltung.Application.Validierung;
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

    public async Task AendernAsync(IReadOnlyCollection<Zuordnungsaenderung> aenderungen, CancellationToken ct = default)
    {
        try
        {
            await AendernVersuchenAsync(aenderungen, ct);
        }
        catch (DbUpdateException)
        {
            // Ein anderer hat dieselbe Zuordnung gerade angelegt oder entfernt: mit dem neuen Stand noch einmal
            try
            {
                await AendernVersuchenAsync(aenderungen, ct);
            }
            catch (DbUpdateException ex)
            {
                throw new FachlicheException(
                    "Die Zuordnung ließ sich nicht speichern. Vielleicht gibt es den Benutzer oder das Turnier nicht mehr.", ex);
            }
        }
    }

    private async Task AendernVersuchenAsync(IReadOnlyCollection<Zuordnungsaenderung> aenderungen, CancellationToken ct)
    {
        var benutzerIds = aenderungen.Select(a => a.BenutzerId).Distinct().ToList();
        var turnierIds = aenderungen.Select(a => a.TurnierId).Distinct().ToList();
        var vorhandene = (await Context.FrischeZuordnungenAsync(
                z => benutzerIds.Contains(z.BenutzerkontoId) && turnierIds.Contains(z.TurnierInstanzId), ct))
            .ToDictionary(z => (z.BenutzerkontoId, z.TurnierInstanzId));
        await Context.OhneVerdeckenAsync(turnierIds, () => SpeichernOderVerwerfenAsync(() =>
        {
            foreach (var aenderung in aenderungen.GroupBy(a => (a.BenutzerId, a.TurnierId)).Select(g => g.Last()))
                Anwenden(aenderung, vorhandene.GetValueOrDefault((aenderung.BenutzerId, aenderung.TurnierId)));
        }, ct), ct);
    }

    /// <summary>Steht die Zuordnung schon wie gewünscht da, ist nichts zu tun. Überschrieben wird nur der Stand, den der
    /// Nutzer gesehen hat (#866).</summary>
    private void Anwenden(Zuordnungsaenderung aenderung, Turnierzuordnung? vorhanden)
    {
        if (vorhanden?.Gruppe == aenderung.Gruppe) return;
        if (vorhanden?.Gruppe != aenderung.Bisher)
            throw new FachlicheException(
                "Die Zuordnung wurde inzwischen an anderer Stelle geändert. „Abbrechen“ lädt den aktuellen Stand.");

        if (aenderung.Gruppe is not { } gruppe) Context.Remove(vorhanden!);
        else if (vorhanden is not null) vorhanden.Gruppe = gruppe;
        else Context.Add(new Turnierzuordnung
        {
            BenutzerkontoId = aenderung.BenutzerId, TurnierInstanzId = aenderung.TurnierId, Gruppe = gruppe
        });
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
