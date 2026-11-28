using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Seed;

/// <summary>Fester Stand einer Rangliste im Seed (Issue #579, #381): Name, Art, Ausgabe-Datum und Quellenangabe.
/// Name und Art zusammen bestimmen, welche Rangliste gemeint ist (#729).</summary>
internal sealed record RanglisteSeedStand(
    string Name, DateOnly Datum, string QuelleText, RanglistenArt Art = RanglistenArt.Mannschaften);

/// <summary>Hält die eine Rangliste eines Namens und einer Art mindestens auf ihrem Seed-Stand (Issue #579, #381, #729).
/// Fehlt sie, entsteht sie neu. Ist sie leer oder älter als der Seed, bekommt die vorhandene Rangliste den Seed-Stand —
/// die Verweise von Verbänden und Runden bleiben so erhalten. Eine neuere Rangliste, etwa von Hand gepflegt, bleibt
/// unangetastet. Was dazugehört, liefert der Aufrufer: die Soll-Einträge (je Mannschaft oder je Land) und die Verweise
/// einer neu angelegten Liste.</summary>
internal sealed class RanglisteSeedAbgleich(TurnierverwaltungDbContext context, Action<int, string> protokollieren)
{
    /// <summary>Soll-Einträge je Mannschaft (Art <see cref="RanglistenArt.Mannschaften"/>).</summary>
    public Task AusfuehrenAsync(
        RanglisteSeedStand stand,
        Func<CancellationToken, Task<IReadOnlyDictionary<int, (int Rang, int? Punkte)>>> sollLaden,
        Func<Rangliste, CancellationToken, Task> beiNeuanlage,
        CancellationToken ct) =>
        AusfuehrenKernAsync(stand, async c => MannschaftenAbgleichen(await sollLaden(c)), beiNeuanlage, ct);

    /// <summary>Soll-Einträge je Land (Art <see cref="RanglistenArt.Laender"/>).</summary>
    public Task AusfuehrenLaenderAsync(
        RanglisteSeedStand stand,
        Func<CancellationToken, Task<IReadOnlyDictionary<int, (int Rang, decimal? Punkte)>>> sollLaden,
        Func<Rangliste, CancellationToken, Task> beiNeuanlage,
        CancellationToken ct) =>
        AusfuehrenKernAsync(stand, async c => LaenderAbgleichen(await sollLaden(c)), beiNeuanlage, ct);

    // Gemeinsamer Ablauf; welche Einträge abgeglichen werden, gibt der Aufrufer über den Abgleich vor.
    private async Task AusfuehrenKernAsync(
        RanglisteSeedStand stand,
        Func<CancellationToken, Task<Action<Rangliste>>> sollLaden,
        Func<Rangliste, CancellationToken, Task> beiNeuanlage,
        CancellationToken ct)
    {
        var rangliste = await context.Ranglisten
            .Include(r => r.Eintraege)
            .Include(r => r.LandEintraege)
            .Where(r => r.Name == stand.Name && r.Art == stand.Art)
            .OrderByDescending(r => r.Datum).ThenByDescending(r => r.Id)
            .FirstOrDefaultAsync(ct);
        if (rangliste is not null && rangliste.AnzahlEintraege > 0 && rangliste.Datum >= stand.Datum)
            return;

        var abgleichen = await sollLaden(ct);
        bool neu = rangliste is null;
        if (rangliste is null)
        {
            rangliste = new Rangliste { Name = stand.Name, Art = stand.Art };
            context.Ranglisten.Add(rangliste);
            await beiNeuanlage(rangliste, ct);
        }
        rangliste.Datum = stand.Datum;
        rangliste.Quelle = stand.QuelleText;
        abgleichen(rangliste);

        await context.SaveChangesAsync(ct);
        protokollieren(1, neu
            ? $"Rangliste „{stand.Name}“ nachgerüstet."
            : $"Rangliste „{stand.Name}“ auf den Stand vom {stand.Datum:dd.MM.yyyy} gebracht.");
    }

    // Schlüssel-Abgleich über die Mannschaft statt Löschen und Neuanlegen.
    private static Action<Rangliste> MannschaftenAbgleichen(IReadOnlyDictionary<int, (int Rang, int? Punkte)> soll) =>
        rangliste => EintragsAbgleich.Abgleichen(rangliste.Eintraege, soll,
            e => e.MannschaftId, s => s.Key,
            s => new RanglistenEintrag { MannschaftId = s.Key },
            (eintrag, s) =>
            {
                eintrag.Rang = s.Value.Rang;
                eintrag.Punkte = s.Value.Punkte;
            });

    // Ebenso über das Land.
    private static Action<Rangliste> LaenderAbgleichen(IReadOnlyDictionary<int, (int Rang, decimal? Punkte)> soll) =>
        rangliste => EintragsAbgleich.Abgleichen(rangliste.LandEintraege, soll,
            e => e.LandId, s => s.Key,
            s => new LandRanglistenEintrag { LandId = s.Key },
            (eintrag, s) =>
            {
                eintrag.Rang = s.Value.Rang;
                eintrag.Punkte = s.Value.Punkte;
            });
}
