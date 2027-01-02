using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

namespace Fussballturnierverwaltung.Application.Turniere;

public interface IVerbandsQuoteRepository : IRepository<VerbandsQuote>
{
    /// <summary>Die Verbände, deren Quote in diesem Turnier eine Gastquote ist (<see cref="Gastregel"/>, #373).</summary>
    Task<IReadOnlySet<int>> GastVerbandIdsAsync(int turnierInstanzId, CancellationToken ct = default);

    Task<IReadOnlyList<VerbandsQuote>> AlleNachTurnierInstanzIdAsync(int turnierInstanzId, CancellationToken ct = default);

    Task<IReadOnlyList<VerbandsQuote>> QuotenErsetzenAsync(int turnierInstanzId, IReadOnlyList<VerbandsQuote> neueQuoten, CancellationToken ct = default);
}
