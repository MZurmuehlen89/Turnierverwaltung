using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Seed;

/// <summary>#592: entfernt aus bestehenden Datenbanken Vereine, die der Seed früher doppelt angelegt hat. Die
/// Nachrüstung legt nur an, was fehlt – ein aus dem Seed gestrichener Verein bliebe sonst stehen. Gelöscht wird nur,
/// was dem früheren Seed-Eintrag noch genau entspricht (der Nutzer hat nichts geändert) und nirgends verwendet wird;
/// alles andere bleibt unangetastet.</summary>
public static class VereinsDublettenBereinigung
{
    /// <summary>Früherer Seed-Eintrag, wie ihn eine unveränderte Datenbank noch enthält.</summary>
    public sealed record EntfernterVerein(
        string Name, string Kurzname, string Land, int Offensiv, int Mittelfeld, int Defensiv, int Heimstaerke, int Auswaertsstaerke);

    /// <summary>Gleicher Verein wie „FAR Rabat“ (AS FAR) – siehe #592.</summary>
    public static readonly IReadOnlyList<EntfernterVerein> Entfernte =
    [
        new("ASFAR Rabat", "ASF", "MAR", 62, 61, 61, 65, 56),
    ];

    public static async Task AusfuehrenAsync(
        TurnierverwaltungDbContext context, Action<int, string> protokollieren, CancellationToken ct)
    {
        var geloescht = 0;
        foreach (var soll in Entfernte)
        {
            var kandidaten = await context.Mannschaften
                .Where(m => m.Name == soll.Name && m.Kurzname == soll.Kurzname && m.Land.FifaCode == soll.Land
                    && m.OffensivRating == soll.Offensiv && m.MittelfeldRating == soll.Mittelfeld
                    && m.DefensivRating == soll.Defensiv && m.Heimstaerke == soll.Heimstaerke
                    && m.Auswaertsstaerke == soll.Auswaertsstaerke)
                .ToListAsync(ct);

            foreach (var verein in kandidaten)
            {
                if (await IstVerwendet(context, verein.Id))
                    continue;
                context.Mannschaften.Remove(verein);
                geloescht++;
            }
        }

        if (geloescht > 0)
        {
            await context.SaveChangesAsync(ct);
            protokollieren(geloescht, "doppelte Vereine entfernt.");
        }
    }

    private static async Task<bool> IstVerwendet(TurnierverwaltungDbContext c, int id) =>
        await c.AuslosungsErgebnisse.AnyAsync(e => e.HeimMannschaftId == id || e.AuswaertsMannschaftId == id)
        || await c.LostopfEintraege.AnyAsync(e => e.MannschaftId == id)
        || await c.RanglistenEintraege.AnyAsync(e => e.MannschaftId == id)
        || await c.Ranglisten.AnyAsync(r => r.PokalsiegerId == id)
        || await c.SpielEreignisse.AnyAsync(e => e.MannschaftId == id)
        || await c.SpielErgebnisse.AnyAsync(e => e.SiegerMannschaftId == id)
        || await c.Spiele.AnyAsync(s => s.HeimMannschaftId == id || s.AuswaertsMannschaftId == id)
        || await c.TurnierGastgeber.AnyAsync(g => g.MannschaftId == id)
        || await c.TurnierTitelverteidiger.AnyAsync(t => t.MannschaftId == id);
}
