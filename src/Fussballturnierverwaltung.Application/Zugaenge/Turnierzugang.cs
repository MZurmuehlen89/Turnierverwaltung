using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Welche Turniere ein Benutzer sieht und welche Gruppe er in ihnen hat (#659), Stand der letzten Prüfung seiner
/// Anmeldung. Vorlagen stehen nie darin. Zwei Stände mit gleichem Inhalt sind gleich.</summary>
public sealed class Turnierzugang : IEquatable<Turnierzugang>
{
    private readonly Dictionary<int, Benutzergruppe> _gruppen;
    private readonly HashSet<int> _sichtbare;

    /// <param name="gruppen">Die Gruppe je zugeordnetem Turnier.</param>
    /// <param name="freigegebene">Turniere, die jeder Angemeldete ansehen darf.</param>
    public Turnierzugang(IReadOnlyDictionary<int, Benutzergruppe> gruppen, IEnumerable<int> freigegebene)
    {
        _gruppen = new(gruppen);
        _sichtbare = [.. gruppen.Keys, .. freigegebene];
        Sichtbare = [.. _sichtbare.Order()];
    }

    public static Turnierzugang Keiner { get; } = new(new Dictionary<int, Benutzergruppe>(), []);

    /// <summary>Die Turniere, die der Benutzer ansehen darf: zugeordnete und freigegebene.</summary>
    public IReadOnlyList<int> Sichtbare { get; }

    public bool Darf(Recht recht, int turnierId) =>
        _gruppen.TryGetValue(turnierId, out var gruppe) && recht.GiltFuer(gruppe);

    public bool DarfIrgendwo(Recht recht) => _gruppen.Values.Any(recht.GiltFuer);

    /// <summary>Nichts ist weggefallen oder anders geworden, höchstens etwas dazugekommen.</summary>
    public bool Enthaelt(Turnierzugang frueher) =>
        _sichtbare.IsSupersetOf(frueher._sichtbare)
        && frueher._gruppen.All(g => _gruppen.TryGetValue(g.Key, out var gruppe) && gruppe == g.Value);

    public bool Equals(Turnierzugang? other) =>
        other is not null && _gruppen.Count == other._gruppen.Count && _sichtbare.Count == other._sichtbare.Count && Enthaelt(other);

    public override bool Equals(object? obj) => Equals(obj as Turnierzugang);

    public override int GetHashCode() => HashCode.Combine(_gruppen.Count, _sichtbare.Sum());
}
