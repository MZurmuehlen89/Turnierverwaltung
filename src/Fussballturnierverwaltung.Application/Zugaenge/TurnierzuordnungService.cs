using Fussballturnierverwaltung.Application.Validierung;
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

    /// <summary>Setzt und entfernt Zuordnungen: alle oder, bei einem Fehler, keine. Setzen lassen sich nur aktive
    /// Benutzer.</summary>
    public async Task AendernAsync(IReadOnlyCollection<Zuordnungsaenderung> aenderungen, CancellationToken ct = default)
    {
        foreach (var amTurnier in aenderungen.GroupBy(a => a.TurnierId))
            await AenderungVerlangenAsync(amTurnier.Key, [.. amTurnier], ct);
        await AktiveVerlangenAsync(aenderungen, ct);
        await repository.AendernAsync(aenderungen, ct);
    }

    private async Task AktiveVerlangenAsync(IReadOnlyCollection<Zuordnungsaenderung> aenderungen, CancellationToken ct)
    {
        var gesetzte = aenderungen.Where(a => a.Gruppe is not null).Select(a => a.BenutzerId).ToList();
        if (gesetzte.Count == 0) return;
        var aktive = (await konten.AlleAsync(ct)).Where(k => !k.Deaktiviert).Select(k => k.Id).ToHashSet();
        if (!aktive.IsSupersetOf(gesetzte))
            throw new FachlicheException("Zuordnen lassen sich nur aktive Benutzer.");
    }

    /// <summary>Eine Turnierleitung vergeben oder einer die Gruppe nehmen darf nur der App-Administrator. Damit ändert auch
    /// keine Turnierleitung ihre eigene Gruppe.</summary>
    private async Task AenderungVerlangenAsync(
        int turnierId, IReadOnlyCollection<Zuordnungsaenderung> aenderungen, CancellationToken ct)
    {
        benutzer.Verlangen(Berechtigung.HelferZuordnen, turnierId);
        if (benutzer.Aktuell.IstAdministrator) return;

        bool betrifftTurnierleitung = aenderungen.Any(a => a.Gruppe == Benutzergruppe.Turnierleitung)
            || (await repository.TeamAsync(turnierId, ct)).Any(m => m.Gruppe == Benutzergruppe.Turnierleitung
                && aenderungen.Any(a => a.BenutzerId == m.BenutzerId));
        if (betrifftTurnierleitung) benutzer.Verlangen(Berechtigung.TurnierleitungZuordnen, turnierId);
    }
}
