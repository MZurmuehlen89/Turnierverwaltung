using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Repositories;

public class TurnierInstanzRepository(TurnierverwaltungDbContext context)
    : GenericRepository<TurnierInstanz>(context), ITurnierInstanzRepository
{
    public async Task<IReadOnlyList<TurnierInstanz>> AlleFindenMitVorlageAsync(CancellationToken ct = default)
        => await Context.TurnierInstanzen
            .OrderByDescending(ti => ti.SaisonOderJahr)
            .ThenBy(ti => ti.Name)
            .ToListAsync(ct);

    public async Task<TurnierInstanz?> FindenNachIdMitRundenAsync(int id, CancellationToken ct = default)
        => await Context.TurnierInstanzen
            .Include(ti => ti.Runden.OrderBy(r => r.Reihenfolge))
                .ThenInclude(r => r.Regelwerk)
            .Include(ti => ti.Runden)
                .ThenInclude(r => r.TabellenBereiche)
            .Include(ti => ti.StandardRegelwerk)
            .Include(ti => ti.Gastgeber)
            .Include(ti => ti.Titelverteidiger)
            .AsSplitQuery()
            .FirstOrDefaultAsync(ti => ti.Id == id, ct);

    public Task<IAsyncDisposable> DefinitionSperrenAsync(int id, CancellationToken ct = default) =>
        Context.DefinitionSperrenAsync(id, ct);

    public Task<bool> AuffrischenAsync(int id, CancellationToken ct = default) => Context.DefinitionAuffrischenAsync(id, ct);

    /// <summary>Ohne den Zufallswert der Teamstärken: Ihn legt die Durchführung fest, und <c>Update()</c> schriebe den alten
    /// Wert der offenen Seite zurück.</summary>
    public override Task AktualisierenAsync(TurnierInstanz entitaet, CancellationToken ct = default) =>
        SpeichernOderVerwerfenAsync(
            () => Context.TurnierInstanzen.Update(entitaet).Property(t => t.StaerkeSeed).IsModified = false, ct);

    public async Task<IReadOnlyList<TurnierInstanz>> AlleNachStatusFindenAsync(TurnierStatus status, CancellationToken ct = default)
        => await Context.TurnierInstanzen
            .Where(ti => ti.Status == status)
            .OrderByDescending(ti => ti.SaisonOderJahr)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<TurnierInstanz>> VorlagenMitUebergaengenAsync(CancellationToken ct = default)
        => await Context.TurnierInstanzen.IgnoreQueryFilters().AsNoTracking()
            .Where(ti => ti.Status == TurnierStatus.Vorlage)
            .Include(ti => ti.Runden.OrderBy(r => r.Reihenfolge))
                .ThenInclude(r => r.Uebergangsregeln)
            .OrderByDescending(ti => ti.SaisonOderJahr)
            .ThenBy(ti => ti.Name)
            .ThenBy(ti => ti.Id)
            .AsSplitQuery()
            .ToListAsync(ct);

    /// <summary>Issue #294: vollständiger Objektgraph für <see cref="Application.Turniere.TurnierKlonService"/>
    /// — Runden inkl. ausgehender Übergangsregeln sowie Verbands-/Landesquoten (nie Spiele/Auslosungen/SimulationsLaeufe).</summary>
    public async Task<TurnierInstanz?> FindenNachIdMitVollstaendigenDatenAsync(int id, CancellationToken ct = default)
        => await Context.TurnierInstanzen
            .Include(ti => ti.Runden.OrderBy(r => r.Reihenfolge))
                .ThenInclude(r => r.Uebergangsregeln)
            .Include(ti => ti.Runden)
                .ThenInclude(r => r.TabellenBereiche)
            .Include(ti => ti.VerbandsQuoten)
            .Include(ti => ti.LandesQuoten)
            .Include(ti => ti.Auslosungen)
                .ThenInclude(a => a.Ergebnisse)
            .AsSplitQuery()
            .FirstOrDefaultAsync(ti => ti.Id == id, ct);

    public async Task<IReadOnlyList<int>> GastgeberIdsAsync(int instanzId, CancellationToken ct = default)
        => await Context.TurnierGastgeber
            .Where(g => g.TurnierInstanzId == instanzId)
            .Select(g => g.MannschaftId)
            .ToListAsync(ct);

    // Kein ExecuteUpdate: die Tests laufen auf EF InMemory.
    public async Task<int> StaerkeSeedSichernAsync(int instanzId, int kandidat, CancellationToken ct = default)
    {
        var instanz = await Context.TurnierInstanzen.FirstAsync(ti => ti.Id == instanzId, ct);
        bool hatErgebnis = await Context.SpielErgebnisse.AnyAsync(e => e.Spiel.TurnierInstanzId == instanzId, ct);
        if (instanz.StaerkeSeed is int vorhanden && hatErgebnis)
            return vorhanden;

        await SpeichernOderVerwerfenAsync(() => instanz.StaerkeSeed = kandidat, ct);
        return kandidat;
    }

    /// <summary>Issue #352: gleicht die Gastgeber per Schlüssel-Diff ab (nur Hinzufügen/Entfernen, kein
    /// Löschen und Neuanlegen unveränderter Einträge).</summary>
    public async Task GastgeberErsetzenAsync(int instanzId, IReadOnlyCollection<int> mannschaftIds, CancellationToken ct = default)
    {
        var soll = mannschaftIds.ToHashSet();
        var alte = await Context.TurnierGastgeber
            .Where(g => g.TurnierInstanzId == instanzId)
            .ToListAsync(ct);

        var vorhanden = alte.Select(g => g.MannschaftId).ToHashSet();

        await SpeichernOderVerwerfenAsync(() =>
        {
            Context.TurnierGastgeber.RemoveRange(alte.Where(g => !soll.Contains(g.MannschaftId)));
            foreach (var id in soll.Where(id => !vorhanden.Contains(id)))
                Context.TurnierGastgeber.Add(new TurnierGastgeber { TurnierInstanzId = instanzId, MannschaftId = id });
        }, ct);
    }

    public async Task<IReadOnlyList<int>> TitelverteidigerIdsAsync(int instanzId, CancellationToken ct = default)
        => await Context.TurnierTitelverteidiger
            .Where(t => t.TurnierInstanzId == instanzId)
            .OrderBy(t => t.Id)
            .Select(t => t.MannschaftId)
            .ToListAsync(ct);

    /// <summary>Issue #577: gleicht die Titelverteidiger per Schlüssel-Diff ab; neue Einträge bekommen aufsteigende
    /// Ids und stehen damit in der Reihenfolge der Eingabe hinter den bestehenden.</summary>
    public async Task TitelverteidigerErsetzenAsync(int instanzId, IReadOnlyCollection<int> mannschaftIds, CancellationToken ct = default)
    {
        var soll = mannschaftIds.ToHashSet();
        var alte = await Context.TurnierTitelverteidiger
            .Where(t => t.TurnierInstanzId == instanzId)
            .ToListAsync(ct);

        var vorhanden = alte.Select(t => t.MannschaftId).ToHashSet();

        await SpeichernOderVerwerfenAsync(() =>
        {
            Context.TurnierTitelverteidiger.RemoveRange(alte.Where(t => !soll.Contains(t.MannschaftId)));
            foreach (var id in mannschaftIds.Where(id => !vorhanden.Contains(id)).Distinct())
                Context.TurnierTitelverteidiger.Add(new TurnierTitelverteidiger { TurnierInstanzId = instanzId, MannschaftId = id });
        }, ct);
    }

    public async Task<IReadOnlyList<TurnierRunde>> RundenErsetzenAsync(int instanzId, IReadOnlyList<TurnierRunde> neueRunden, CancellationToken ct = default)
    {
        var alte = await Context.TurnierRunden
            .Include(r => r.TabellenBereiche)
            .Where(r => r.TurnierInstanzId == instanzId)
            .OrderBy(r => r.Reihenfolge)
            .ToListAsync(ct);

        var entfernte = alte.Skip(neueRunden.Count).ToList();
        var entfernteIds = entfernte.Select(r => r.Id).ToHashSet();

        // Uebergangsregeln, die eine entfernte Runde als Zielrunde referenzieren, muessen explizit
        // mitgeloescht werden: die Quellrunden-Beziehung cascadet bereits ueber die DB-Konfiguration
        // (OnDelete Cascade), die Zielrunden-Beziehung ist bewusst Restrict und wird von EF nicht
        // automatisch mitgezogen. Ohne diesen Cleanup wirft SaveChangesAsync eine "association ...
        // severed but the relationship is required"-Exception fuer jede in diesem DbContext bereits
        // getrackte Uebergangsregel, die noch auf die entfernte Zielrunde zeigt — z.B. weil der
        // "Ausgehende Übergangsregeln"-Bereich (Issue #186) sie beim Betrachten der Quellrunde geladen hat.
        // Geladen wird vor der ersten Änderung: Scheitert die Abfrage, ist noch nichts zurückzunehmen (#739).
        var betroffeneZielregeln = entfernte.Count == 0
            ? []
            : await Context.Uebergangsregeln.Where(u => entfernteIds.Contains(u.ZielRundeId)).ToListAsync(ct);

        await SpeichernOderVerwerfenAsync(() =>
        {
            // Update existing rounds in-place to preserve IDs referenced by Auslosungen
            foreach (var (alt, neu) in alte.Zip(neueRunden))
                RundeUebernehmen(alt, neu);

            // Add rounds if the new list is longer
            Context.TurnierRunden.AddRange(neueRunden.Skip(alte.Count));

            // Delete rounds that no longer exist (FK violation here = correct — round has active Auslosung)
            Context.Uebergangsregeln.RemoveRange(betroffeneZielregeln);
            Context.TurnierRunden.RemoveRange(entfernte);
        }, ct);

        // Positionsgleich zu neueRunden zurückgeben, jetzt mit echten Ids (bestehende Runden über
        // alte[i], neu hinzugefügte Runden über neueRunden[i] — EF befüllt deren Id nach SaveChanges).
        var ergebnis = new List<TurnierRunde>(neueRunden.Count);
        for (int i = 0; i < neueRunden.Count; i++)
            ergebnis.Add(i < alte.Count ? alte[i] : neueRunden[i]);
        return ergebnis;
    }

    private void RundeUebernehmen(TurnierRunde alt, TurnierRunde neu)
    {
        alt.Name                      = neu.Name;
        alt.Reihenfolge               = neu.Reihenfolge;
        alt.Rundenart                 = neu.Rundenart;
        alt.EingangsMannschaftsanzahl = neu.EingangsMannschaftsanzahl;
        alt.AusgangsMannschaftsanzahl = neu.AusgangsMannschaftsanzahl;
        alt.GruppenAnzahl             = neu.GruppenAnzahl;
        alt.RegelwerkId               = neu.RegelwerkId;
        alt.MitRueckspiel             = neu.MitRueckspiel;
        alt.AuswaertstorRegelAktiv    = neu.AuswaertstorRegelAktiv;
        alt.NeutralerSpielort         = neu.NeutralerSpielort;
        alt.Ueberraschungsfaktor      = neu.Ueberraschungsfaktor;
        alt.Spielbedeutung            = neu.Spielbedeutung;
        alt.Punktevortrag             = neu.Punktevortrag;
        alt.KonfigurationJson         = neu.KonfigurationJson;
        alt.EingangUeberUebergangsregeln = neu.EingangUeberUebergangsregeln;
        alt.PaarungFestVorgegeben     = neu.PaarungFestVorgegeben;
        alt.VorgegebeneAuslosungsart  = neu.VorgegebeneAuslosungsart;
        alt.VorgegebeneAuslosungsregeln = [.. neu.VorgegebeneAuslosungsregeln];
        alt.VorgegebeneGruppenposition = neu.VorgegebeneGruppenposition;
        alt.GastgeberGruppen = [.. neu.GastgeberGruppen];
        alt.TitelverteidigerGruppe = neu.TitelverteidigerGruppe;
        alt.KombinationstabelleJson   = neu.KombinationstabelleJson;
        alt.TopfrasterJson            = neu.TopfrasterJson;
        alt.StandardRanglisteId = neu.StandardRanglisteId;
        alt.Topfregel                 = neu.Topfregel;
        alt.MeisterTopLaenderAnzahl   = neu.MeisterTopLaenderAnzahl;
        alt.LaenderRanglisteId        = neu.LaenderRanglisteId;
        alt.GegnerJeTopf              = neu.GegnerJeTopf;
        TabellenBereicheAbgleichen(alt, neu);
    }

    // Issue #420: positionsgleich wie die Runden selbst — bestehende Bereiche werden überschrieben, überzählige
    // entfernt (Kaskade über die Pflicht-Beziehung), fehlende ergänzt.
    private void TabellenBereicheAbgleichen(TurnierRunde alt, TurnierRunde neu)
    {
        var alteBereiche = alt.TabellenBereiche.OrderBy(b => b.PlatzVon).ThenBy(b => b.Id).ToList();
        var neueBereiche = neu.TabellenBereiche.ToList();

        for (int i = 0; i < Math.Min(alteBereiche.Count, neueBereiche.Count); i++)
        {
            alteBereiche[i].PlatzVon    = neueBereiche[i].PlatzVon;
            alteBereiche[i].PlatzBis    = neueBereiche[i].PlatzBis;
            alteBereiche[i].Art         = neueBereiche[i].Art;
            alteBereiche[i].Bezeichnung = neueBereiche[i].Bezeichnung;
        }

        Context.TabellenBereiche.RemoveRange(alteBereiche.Skip(neueBereiche.Count));
        foreach (var bereich in neueBereiche.Skip(alteBereiche.Count))
            alt.TabellenBereiche.Add(bereich);
    }

    // Löscht in einer Transaktion (#740), in der richtigen Reihenfolge:
    //   1. TurnierBaum (zirkuläre Knoten-Refs → Knoten → Baum)
    //   2. Spiele (non-nullable TurnierInstanzId mit NoAction; SQL Server erlaubte keinen
    //      zweiten Cascade-Pfad neben TurnierInstanz→TurnierRunde→Spiel, mit PostgreSQL (#49) unverändert)
    //   3. TurnierInstanz (cascadet TurnierRunden)
    public async Task LoeschenMitSpielen(int id, CancellationToken ct = default)
    {
        var instanz = await Context.TurnierInstanzen.FindAsync([id], ct);
        if (instanz is null) return;
        var baum = await Context.TurnierBaeume
            .Include(b => b.Knoten)
            .FirstOrDefaultAsync(b => b.TurnierInstanzId == id, ct);

        await InTransaktionSpeichernUndLoeschenAsync(
            turnierId: null,
            () =>
            {
                if (baum is not null) TurnierBaumLoeschung.VerweiseLoesen(baum);
            },
            async () =>
            {
                if (baum is not null) await TurnierBaumLoeschung.ZeilenLoeschenAsync(Context, baum.Id, ct);
                await Context.Spiele.Where(s => s.TurnierInstanzId == id).ExecuteDeleteAsync(ct);
                await Context.TurnierInstanzen.Where(i => i.Id == id).ExecuteDeleteAsync(ct);
            },
            ct);

        KaskadeImKontext.AusKontextNehmen(Context, instanz);
    }
}
