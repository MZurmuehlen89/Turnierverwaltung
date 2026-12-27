using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Ein Mitglied des Turnierteams.</summary>
public sealed record Teammitglied(int BenutzerId, string Name, bool Deaktiviert, Benutzergruppe Gruppe);

/// <summary>Ein Turnier eines Benutzers.</summary>
public sealed record BenutzerTurnier(int TurnierId, string Name, string SaisonOderJahr, Benutzergruppe Gruppe);

/// <summary>Ein Benutzer, der sich einem Turnier zuordnen lässt.</summary>
public sealed record WaehlbarerBenutzer(int Id, string Name);

/// <summary>Ein Turnier, das sich einem Benutzer zuordnen lässt.</summary>
public sealed record WaehlbaresTurnier(int Id, string Name, string SaisonOderJahr);

/// <summary>Wer in welchem Turnier welche Gruppe hat (#847). Dieselben Daten von zwei Seiten: am Turnier und am Benutzer.</summary>
public interface ITurnierzuordnungRepository
{
    Task<IReadOnlyList<Teammitglied>> TeamAsync(int turnierId, CancellationToken ct = default);

    Task<IReadOnlyList<BenutzerTurnier>> TurniereAsync(int benutzerId, CancellationToken ct = default);

    /// <summary>Was der Benutzer sehen darf und seine Gruppe je Turnier, ohne Vorlagen (#659).</summary>
    Task<Turnierzugang> ZugangAsync(int benutzerId, CancellationToken ct = default);

    /// <summary>Aktive Benutzer, die noch nicht zum Team gehören.</summary>
    Task<IReadOnlyList<WaehlbarerBenutzer>> WaehlbareBenutzerAsync(int turnierId, CancellationToken ct = default);

    /// <summary>Turniere (keine Vorlagen), denen der Benutzer noch nicht zugeordnet ist.</summary>
    Task<IReadOnlyList<WaehlbaresTurnier>> WaehlbareTurniereAsync(int benutzerId, CancellationToken ct = default);

    /// <summary>Ordnet jeden Benutzer jedem Turnier zu, in einem Speichervorgang. Eine vorhandene Zuordnung bekommt die
    /// neue Gruppe.</summary>
    /// <exception cref="InvalidOperationException">Ein Benutzer oder Turnier ist inzwischen gelöscht.</exception>
    Task SetzenAsync(IReadOnlyCollection<int> benutzerIds, IReadOnlyCollection<int> turnierIds, Benutzergruppe gruppe,
        CancellationToken ct = default);

    Task EntfernenAsync(int benutzerId, int turnierId, CancellationToken ct = default);
}
