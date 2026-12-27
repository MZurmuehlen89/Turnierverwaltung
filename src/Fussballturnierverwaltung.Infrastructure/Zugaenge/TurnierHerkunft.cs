using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Zugaenge;

/// <summary>Das Turnier zu einer Id (#659), als Projektion: Was der Kontext schon geladen hat, zählt nicht.</summary>
public sealed class TurnierHerkunft(TurnierverwaltungDbContext context) : ITurnierHerkunft
{
    public async Task<IReadOnlyDictionary<int, int>> TurniereAsync(
        Turnierteil teil, IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        var paare = teil switch
        {
            Turnierteil.Runde     => context.TurnierRunden.Where(r => ids.Contains(r.Id)).Select(r => new { r.Id, r.TurnierInstanzId }),
            Turnierteil.Spiel     => context.Spiele.Where(s => ids.Contains(s.Id)).Select(s => new { s.Id, s.TurnierInstanzId }),
            Turnierteil.Auslosung => context.Auslosungen.Where(a => ids.Contains(a.Id)).Select(a => new { a.Id, a.TurnierInstanzId }),
            _                     => throw new ArgumentOutOfRangeException(nameof(teil), teil, null)
        };
        return await paare.ToDictionaryAsync(p => p.Id, p => p.TurnierInstanzId, ct);
    }
}
