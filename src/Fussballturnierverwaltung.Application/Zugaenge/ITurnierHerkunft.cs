namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Woran eine Id hängt, deren Turnier gesucht ist.</summary>
public enum Turnierteil
{
    Runde,
    Spiel,
    Auslosung
}

/// <summary>Findet das Turnier zu einer Id aus den gespeicherten Daten (#659), nie aus dem, was der Aufrufer behauptet.</summary>
public interface ITurnierHerkunft
{
    /// <summary>Das Turnier je Id; unbekannte Ids fehlen.</summary>
    Task<IReadOnlyDictionary<int, int>> TurniereAsync(
        Turnierteil teil, IReadOnlyCollection<int> ids, CancellationToken ct = default);
}
