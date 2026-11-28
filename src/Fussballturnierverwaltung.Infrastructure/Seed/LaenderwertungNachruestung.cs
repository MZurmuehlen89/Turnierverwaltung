using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Seed;

/// <summary>Issue #729: hält die eine UEFA-Länderwertung mindestens auf dem Seed-Stand (Ablauf in
/// <see cref="RanglisteSeedAbgleich"/>). Eine neu angelegte Liste bekommt <b>keine</b> Verweise: weder Verbände noch
/// Länder noch Runden zeigen auf sie, die Länderwertung ist nur Grundlage der Topfregel in #577.</summary>
internal static class LaenderwertungNachruestung
{
    private static readonly RanglisteSeedStand _stand = new(
        LaenderwertungSeedDaten.RANGLISTE, LaenderwertungSeedDaten.DATUM, LaenderwertungSeedDaten.QUELLE_TEXT,
        RanglistenArt.Laender);

    public static Task AusfuehrenAsync(
        TurnierverwaltungDbContext context, Action<int, string> protokollieren, CancellationToken ct) =>
        new RanglisteSeedAbgleich(context, protokollieren).AusfuehrenLaenderAsync(
            _stand,
            async c => SollEintraege(await LaenderJeCodeAsync(context, c)),
            (_, _) => Task.CompletedTask,
            ct);

    // Je FIFA-Code das Land; der Code ist eindeutig (Land.FifaCode, großgeschrieben).
    private static async Task<Dictionary<string, int>> LaenderJeCodeAsync(
        TurnierverwaltungDbContext context, CancellationToken ct) =>
        await context.Laender.ToDictionaryAsync(l => l.FifaCode, l => l.Id, ct);

    // Der Rang kommt aus der Position in den Seed-Daten — fehlt ein Land (gelöscht), bleibt eine Lücke statt
    // verschobener Ränge.
    private static IReadOnlyDictionary<int, (int Rang, decimal? Punkte)> SollEintraege(IReadOnlyDictionary<string, int> idJeCode) =>
        LaenderwertungSeedDaten.Eintraege
            .Select((e, i) => (e, Rang: i + 1))
            .Where(x => idJeCode.ContainsKey(x.e.FifaCode))
            .ToDictionary(x => idJeCode[x.e.FifaCode], x => (x.Rang, (decimal?)x.e.Punkte));
}
