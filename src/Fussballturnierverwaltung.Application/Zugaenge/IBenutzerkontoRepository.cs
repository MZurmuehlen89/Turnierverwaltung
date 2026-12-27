using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Benutzer ändern App und Web-Server gleichzeitig (#658): Gelesen wird deshalb immer der Stand der Datenbank,
/// nie ein im Kontext gemerkter.</summary>
public interface IBenutzerkontoRepository
{
    /// <summary>Alle Benutzer nach Name und Id.</summary>
    Task<IReadOnlyList<Benutzerkonto>> AlleAsync(CancellationToken ct = default);

    Task<Benutzerkonto?> FindenAsync(int id, CancellationToken ct = default);

    Task HinzufuegenAsync(Benutzerkonto konto, CancellationToken ct = default);

    /// <summary>Lädt den Benutzer frisch, wendet <paramref name="aendern"/> an und speichert. Kommt eine andere Änderung
    /// dazwischen, beginnt das von vorn; <paramref name="aendern"/> muss also jedes Mal selbst prüfen, ob es noch darf.
    /// Gibt es den Benutzer nicht mehr, kommt <c>default</c> zurück.</summary>
    Task<T?> AendernAsync<T>(int id, Func<Benutzerkonto, T> aendern, CancellationToken ct = default);

    /// <summary>Die Ids aller Benutzer, die mindestens einem Turnier zugeordnet sind.</summary>
    Task<IReadOnlySet<int>> ZugeordneteAsync(CancellationToken ct = default);

    /// <summary>Löscht den Benutzer, wenn <paramref name="pruefen"/> nicht wirft. Übergeben wird, ob er gerade einem
    /// Turnier zugeordnet ist.</summary>
    Task LoeschenAsync(int id, Action<bool> pruefen, CancellationToken ct = default);

    /// <summary>Wie <see cref="AendernAsync{T}"/>, entfernt aber im selben Speichervorgang alle Turnierzuordnungen.</summary>
    /// <returns><c>false</c>, wenn es den Benutzer nicht mehr gibt.</returns>
    Task<bool> AendernOhneTurniereAsync(int id, Action<Benutzerkonto> aendern, CancellationToken ct = default);
}
