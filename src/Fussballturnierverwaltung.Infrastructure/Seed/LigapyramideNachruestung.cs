using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Seed.Daten;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Seed;

/// <summary>Issue #393, #580: legt jede Ligapyramide der Seed-Daten samt Abschnitten und Profigrenze an, sofern sie
/// fehlt — bei neuen wie bei bestehenden Datenbanken. Sie hat keine Ranglisten-Quelle (von Hand gepflegt). Eine neue
/// Pyramide wird die Rangliste ihres Landes, solange das Land noch keine hat (#572). Eine vorhandene Rangliste gleichen
/// Namens bleibt unangetastet. Vereine werden im Land der Pyramide und in ihren Gastländern gesucht (#582). Den
/// Pokalsieger (#583) setzt sie beim Anlegen; bestehende Pyramiden bekamen ihn einmalig über
/// <see cref="PokalsiegerNachruestung"/>.</summary>
internal static class LigapyramideNachruestung
{
    public static async Task AusfuehrenAsync(
        TurnierverwaltungDbContext context, Action<int, string> protokollieren, CancellationToken ct)
    {
        int angelegt = 0;
        foreach (var pyramide in LigapyramidenSeedDaten.Alle)
            if (await NachruestenAsync(context, pyramide, ct))
                angelegt++;
        if (angelegt > 0)
            protokollieren(angelegt, "Ligapyramiden nachgerüstet.");

        int repariert = await DatenReparierenAsync(context, ct);
        if (repariert > 0)
            protokollieren(repariert, "Ligapyramiden: fehlendes Datum ergänzt.");
    }

    // Ältere Seed-Läufe legten manche Pyramiden mit Datum DateOnly.MinValue an (Reihenfolge der statischen Felder, in der
    // Datenbank „-infinity“); die Ranglistenseite scheiterte daran. Nur dieses Datum wird ersetzt, ein vom Nutzer
    // gesetztes bleibt.
    private static async Task<int> DatenReparierenAsync(TurnierverwaltungDbContext context, CancellationToken ct)
    {
        var datumJeName = LigapyramidenSeedDaten.Alle.ToDictionary(p => p.Name, p => p.Datum);
        var namen = datumJeName.Keys.ToList();
        var defekte = await context.Ranglisten
            .Where(r => r.Datum == DateOnly.MinValue && namen.Contains(r.Name))
            .ToListAsync(ct);
        foreach (var rangliste in defekte)
            rangliste.Datum = datumJeName[rangliste.Name];
        if (defekte.Count > 0)
            await context.SaveChangesAsync(ct);
        return defekte.Count;
    }

    private static async Task<bool> NachruestenAsync(
        TurnierverwaltungDbContext context, LigapyramidenSeedDaten.Pyramide pyramide, CancellationToken ct)
    {
        if (await context.Ranglisten.AnyAsync(r => r.Name == pyramide.Name, ct)) return false;

        var rangliste = RanglisteErstellen(pyramide, await VereinsIdsAsync(context, pyramide, ct));
        context.Ranglisten.Add(rangliste);
        // Nur beim Anlegen: ein später entfernter oder geänderter Verweis bleibt, wie der Nutzer ihn gesetzt hat.
        if (await context.Laender.FirstOrDefaultAsync(l => l.FifaCode == pyramide.Land && l.RanglisteId == null, ct) is { } land)
            land.Rangliste = rangliste;
        await context.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Id je Vereinsname im Land der Pyramide und in ihren Gastländern; bei gleichem Namen in mehreren Ländern
    /// gewinnt der Verein des eigenen Landes (#582).</summary>
    private static async Task<Dictionary<string, int>> VereinsIdsAsync(
        TurnierverwaltungDbContext context, LigapyramidenSeedDaten.Pyramide pyramide, CancellationToken ct)
    {
        var laender = pyramide.VereinsLaender.ToList();
        var vereine = await context.Mannschaften
            .Where(m => laender.Contains(m.Land.FifaCode))
            .Select(m => new { m.Id, m.Name, m.Land.FifaCode })
            .ToListAsync(ct);
        return vereine
            .GroupBy(v => v.Name)
            .ToDictionary(g => g.Key, g => g.OrderBy(v => laender.IndexOf(v.FifaCode)).ThenBy(v => v.Id).First().Id);
    }

    // Der Platz kommt aus der Position in den Seed-Daten, nicht aus der Zahl gefundener Vereine — fehlt ein Verein
    // (gelöscht, umbenannt oder gar nicht im Seed), bleibt eine Lücke, und die Abschnittsgrenzen stimmen weiter.
    private static Rangliste RanglisteErstellen(
        LigapyramidenSeedDaten.Pyramide pyramide, IReadOnlyDictionary<string, int> idJeName)
    {
        var rangliste = new Rangliste
        {
            Name                   = pyramide.Name,
            Datum                  = pyramide.Datum,
            Quelle                 = pyramide.QuelleText,
            ProfigrenzeSpielklasse = pyramide.Profigrenze,
            PokalsiegerId          = pyramide.Pokalsieger is { } pokalsieger && idJeName.TryGetValue(pokalsieger, out var siegerId)
                ? siegerId
                : null
        };

        int platz = 0;
        foreach (var abschnitt in pyramide.Abschnitte)
        {
            foreach (var name in abschnitt.Vereine)
            {
                platz++;
                if (name is not null && idJeName.TryGetValue(name, out var id))
                    rangliste.Eintraege.Add(new RanglistenEintrag { MannschaftId = id, Rang = platz });
            }
            rangliste.Abschnitte.Add(new RanglistenAbschnitt
            {
                Name = abschnitt.Name, Spielklasse = abschnitt.Spielklasse, BisPlatz = platz
            });
        }
        return rangliste;
    }
}
