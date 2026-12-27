using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Wer gehört mit welcher Gruppe zu welchem Turnier (#847)? Turnier und Benutzer zeigen und ändern hier dieselben
/// Daten: das Turnierteam auch für die Turnierleitung, die Turniere eines Benutzers nur für den App-Administrator (#659).</summary>
public sealed class TurnierzuordnungService(
    ITurnierzuordnungRepository repository, IBenutzerkontoRepository konten, IAktuellerBenutzer benutzer)
{
    // ── Am Turnier ─────────────────────────────────

    public Task<IReadOnlyList<Teammitglied>> TeamAbrufenAsync(int turnierId, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.HelferZuordnen, turnierId);
        return repository.TeamAsync(turnierId, ct);
    }

    public Task<IReadOnlyList<WaehlbarerBenutzer>> WaehlbareBenutzerAbrufenAsync(int turnierId, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.HelferZuordnen, turnierId);
        return repository.WaehlbareBenutzerAsync(turnierId, ct);
    }

    // ── Am Benutzer ────────────────────────────────

    public Task<IReadOnlyList<BenutzerTurnier>> TurniereAbrufenAsync(int benutzerId, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.BenutzerVerwalten);
        return repository.TurniereAsync(benutzerId, ct);
    }

    public Task<IReadOnlyList<WaehlbaresTurnier>> WaehlbareTurniereAbrufenAsync(int benutzerId, CancellationToken ct = default)
    {
        benutzer.Verlangen(Berechtigung.BenutzerVerwalten);
        return repository.WaehlbareTurniereAsync(benutzerId, ct);
    }

    // ── Ändern ─────────────────────────────────────

    /// <summary>Ordnet jeden der aktiven Benutzer jedem der Turniere mit derselben Gruppe zu: alle oder, bei einem Fehler,
    /// keinen. Eine vorhandene Zuordnung bekommt die neue Gruppe.</summary>
    public async Task ZuordnenAsync(IReadOnlyCollection<int> benutzerIds, IReadOnlyCollection<int> turnierIds,
        Benutzergruppe gruppe, CancellationToken ct = default)
    {
        foreach (int turnierId in turnierIds)
            await AenderungVerlangenAsync(turnierId, benutzerIds, gruppe, ct);
        var aktive = (await konten.AlleAsync(ct)).Where(k => !k.Deaktiviert).Select(k => k.Id).ToHashSet();
        if (!aktive.IsSupersetOf(benutzerIds))
            throw new InvalidOperationException("Zuordnen lassen sich nur aktive Benutzer.");
        await repository.SetzenAsync(benutzerIds, turnierIds, gruppe, ct);
    }

    public async Task EntfernenAsync(int benutzerId, int turnierId, CancellationToken ct = default)
    {
        await AenderungVerlangenAsync(turnierId, [benutzerId], neueGruppe: null, ct);
        await repository.EntfernenAsync(benutzerId, turnierId, ct);
    }

    /// <summary>Eine Turnierleitung vergeben oder einer die Gruppe nehmen darf nur der App-Administrator. Damit ändert auch
    /// keine Turnierleitung ihre eigene Gruppe.</summary>
    private async Task AenderungVerlangenAsync(
        int turnierId, IReadOnlyCollection<int> benutzerIds, Benutzergruppe? neueGruppe, CancellationToken ct)
    {
        benutzer.Verlangen(Berechtigung.HelferZuordnen, turnierId);
        if (benutzer.Aktuell.IstAdministrator) return;

        bool betrifftTurnierleitung = neueGruppe == Benutzergruppe.Turnierleitung
            || (await repository.TeamAsync(turnierId, ct))
                .Any(m => m.Gruppe == Benutzergruppe.Turnierleitung && benutzerIds.Contains(m.BenutzerId));
        if (betrifftTurnierleitung) benutzer.Verlangen(Berechtigung.TurnierleitungZuordnen, turnierId);
    }
}
