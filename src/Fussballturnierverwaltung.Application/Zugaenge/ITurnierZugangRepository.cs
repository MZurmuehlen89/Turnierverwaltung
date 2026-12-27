using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Zugänge ändern App und Web-Server gleichzeitig (#658): Gelesen wird deshalb immer der Stand der Datenbank,
/// nie ein im Kontext gemerkter.</summary>
public interface ITurnierZugangRepository
{
    /// <summary>Alle Zugänge, oder nur die eines Turniers, nach Bezeichnung und Id.</summary>
    Task<IReadOnlyList<TurnierZugang>> AlleAsync(int? turnierInstanzId = null, CancellationToken ct = default);

    Task<TurnierZugang?> FindenAsync(int id, CancellationToken ct = default);

    Task HinzufuegenAsync(TurnierZugang zugang, CancellationToken ct = default);

    /// <summary>Lädt den Zugang frisch, wendet <paramref name="aendern"/> an und speichert. Kommt eine andere Änderung
    /// dazwischen, beginnt das von vorn; <paramref name="aendern"/> muss also jedes Mal selbst prüfen, ob es noch darf.
    /// Gibt es den Zugang nicht mehr, kommt <c>default</c> zurück.</summary>
    Task<T?> AendernAsync<T>(int id, Func<TurnierZugang, T> aendern, CancellationToken ct = default);

    Task LoeschenAsync(int id, CancellationToken ct = default);
}
