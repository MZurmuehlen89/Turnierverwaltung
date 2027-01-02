using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

public class VerbandsQuoteRepository(TurnierverwaltungDbContext context)
    : GenericRepository<VerbandsQuote>(context), IVerbandsQuoteRepository
{
    public async Task<IReadOnlyList<VerbandsQuote>> AlleNachTurnierInstanzIdAsync(int turnierInstanzId, CancellationToken ct = default)
    {
        var quoten = await Context.VerbandsQuoten
            .Include(q => q.Verband)
            .Where(q => q.TurnierInstanzId == turnierInstanzId)
            .OrderBy(q => q.Verband.Name)
            .ToListAsync(ct);
        await Context.QuotenAuffrischenAsync(quoten, q => q.TurnierInstanzId == turnierInstanzId, ct);
        return quoten;
    }

    public async Task<IReadOnlySet<int>> GastVerbandIdsAsync(int turnierInstanzId, CancellationToken ct = default)
    {
        var turnier = await Context.TurnierInstanzen
            .AsNoTracking()
            .Where(i => i.Id == turnierInstanzId)
            .Select(i => new { i.Verband, i.LandId })
            .FirstOrDefaultAsync(ct);
        var verbaende = await Context.VerbandsQuoten
            .Where(q => q.TurnierInstanzId == turnierInstanzId)
            .Select(q => q.VerbandId)
            .ToListAsync(ct);
        return verbaende.Where(id => Gastregel.IstGast(turnier?.Verband, turnier?.LandId, id)).ToHashSet();
    }

    /// <summary>Synchronisiert per Schlüssel-Diff statt Löschen+Neuanlegen (Nutzer-Vorgabe: grundsätzlich
    /// Insert/Update statt Löschen+Neuanlegen, Delete nur für tatsächlich weggefallene Zeilen — analog
    /// TurnierVorlageRepository.RundenErsetzenAsync). VerbandId identifiziert die Zeile eindeutig je
    /// TurnierInstanz, Anzahl ist das einzige veränderliche Feld.</summary>
    public async Task<IReadOnlyList<VerbandsQuote>> QuotenErsetzenAsync(int turnierInstanzId, IReadOnlyList<VerbandsQuote> neueQuoten, CancellationToken ct = default)
    {
        // Lesen und Schreiben ohne ein zweites Gerät dazwischen (#866), und nur auf dem gesehenen Stand (#656)
        await using var sperre = await Context.DefinitionSperrenAsync(turnierInstanzId, ct);
        var alte = await Context.VerbandsQuoten.Where(q => q.TurnierInstanzId == turnierInstanzId).ToListAsync(ct);
        var alteNachVerband = alte.ToDictionary(q => q.VerbandId);

        var ergebnis = new List<VerbandsQuote>(neueQuoten.Count);
        var neueVerbandIds = new HashSet<int>();

        await SpeichernOderVerwerfenAsync(() =>
        {
            foreach (var neu in neueQuoten)
            {
                neueVerbandIds.Add(neu.VerbandId);
                if (alteNachVerband.TryGetValue(neu.VerbandId, out var bestehend))
                {
                    AnzahlSetzen(bestehend, neu.Anzahl);
                    ergebnis.Add(bestehend);
                }
                else
                {
                    Context.VerbandsQuoten.Add(neu);
                    ergebnis.Add(neu);
                }
            }

            Context.VerbandsQuoten.RemoveRange(alte.Where(q => !neueVerbandIds.Contains(q.VerbandId)));
        }, ct);
        return ergebnis;
    }

    /// <summary>Ausdrücklich als geändert, siehe <see cref="LandesQuoteRepository"/> (#866).</summary>
    private void AnzahlSetzen(VerbandsQuote quote, int anzahl)
    {
        quote.Anzahl = anzahl;
        Context.Entry(quote).Property(q => q.Anzahl).IsModified = true;
    }
}
