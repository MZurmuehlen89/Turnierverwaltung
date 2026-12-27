using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Wer gehört mit welcher Gruppe zu welchem Turnier (#847)? Turnier und Benutzer zeigen und ändern hier dieselben
/// Daten. Bis #659 nur für den App-Administrator.</summary>
public sealed class TurnierzuordnungService(
    ITurnierzuordnungRepository repository, IBenutzerkontoRepository konten, IAktuellerBenutzer benutzer)
{
    // ── Am Turnier ─────────────────────────────────

    public Task<IReadOnlyList<Teammitglied>> TeamAbrufenAsync(int turnierId, CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        return repository.TeamAsync(turnierId, ct);
    }

    public Task<IReadOnlyList<WaehlbarerBenutzer>> WaehlbareBenutzerAbrufenAsync(int turnierId, CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        return repository.WaehlbareBenutzerAsync(turnierId, ct);
    }

    // ── Am Benutzer ────────────────────────────────

    public Task<IReadOnlyList<BenutzerTurnier>> TurniereAbrufenAsync(int benutzerId, CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        return repository.TurniereAsync(benutzerId, ct);
    }

    public Task<IReadOnlyList<WaehlbaresTurnier>> WaehlbareTurniereAbrufenAsync(int benutzerId, CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        return repository.WaehlbareTurniereAsync(benutzerId, ct);
    }

    // ── Ändern ─────────────────────────────────────

    /// <summary>Ordnet jeden der aktiven Benutzer jedem der Turniere mit derselben Gruppe zu: alle oder, bei einem Fehler,
    /// keinen. Eine vorhandene Zuordnung bekommt die neue Gruppe.</summary>
    public async Task ZuordnenAsync(IReadOnlyCollection<int> benutzerIds, IReadOnlyCollection<int> turnierIds,
        Benutzergruppe gruppe, CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        var aktive = (await konten.AlleAsync(ct)).Where(k => !k.Deaktiviert).Select(k => k.Id).ToHashSet();
        if (!aktive.IsSupersetOf(benutzerIds))
            throw new InvalidOperationException("Zuordnen lassen sich nur aktive Benutzer.");
        await repository.SetzenAsync(benutzerIds, turnierIds, gruppe, ct);
    }

    public Task EntfernenAsync(int benutzerId, int turnierId, CancellationToken ct = default)
    {
        benutzer.NurAdministrator();
        return repository.EntfernenAsync(benutzerId, turnierId, ct);
    }
}
