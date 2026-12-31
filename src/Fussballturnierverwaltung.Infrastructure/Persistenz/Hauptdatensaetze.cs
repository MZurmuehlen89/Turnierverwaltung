using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz;

/// <summary>Zu welchem Datensatz ein geänderter Teil gehört (#660): Wer eine Punkteregel ändert, hat das Regelwerk
/// geändert. Zur Turnierdefinition zählt alles, was ihre vier Reiter pflegen; Spiele und Auslosungen der
/// Durchführung gehören nicht dazu.</summary>
/// <param name="eintraege">Die Einträge des Speichervorgangs, einmal gelesen.</param>
internal sealed class Hauptdatensaetze(
    DbContext context, IReadOnlyList<EntityEntry> eintraege, bool asynchron, CancellationToken ct)
{
    // Einmal aufgebaut: Eine Turniersimulation speichert tausende Ereignisse, und jede Suche über Local durchsuchte
    // den ganzen Kontext nach Änderungen.
    private Dictionary<int, SpielErgebnis?>? _ergebnisse;

    /// <summary>Alle übergeordneten Datensätze, vom nächsten an aufwärts.</summary>
    public async IAsyncEnumerable<EntityEntry> ZuAsync(EntityEntry eintrag)
    {
        for (var haupt = await NaechsterAsync(eintrag.Entity); haupt is not null; haupt = await NaechsterAsync(haupt))
            yield return context.Entry(haupt);
    }

    private async ValueTask<object?> NaechsterAsync(object teil) => teil switch
    {
        TurnierRunde r            => await FindenAsync<TurnierInstanz>(r.TurnierInstanzId),
        Uebergangsregel u         => await FindenAsync<TurnierRunde>(u.QuellRundeId),
        TabellenBereich b         => await FindenAsync<TurnierRunde>(b.TurnierRundeId),
        VerbandsQuote q           => await FindenAsync<TurnierInstanz>(q.TurnierInstanzId),
        LandesQuote q             => await FindenAsync<TurnierInstanz>(q.TurnierInstanzId),
        TurnierGastgeber g        => await FindenAsync<TurnierInstanz>(g.TurnierInstanzId),
        TurnierTitelverteidiger t => await FindenAsync<TurnierInstanz>(t.TurnierInstanzId),
        Turnierzuordnung z        => await FindenAsync<TurnierInstanz>(z.TurnierInstanzId),
        Auslosung a               => await VorbelegtesTurnierAsync(a),
        Lostopf l                 => await FindenAsync<Auslosung>(l.AuslosungId),
        LostopfEintrag e          => await FindenAsync<Lostopf>(e.LostopfId),
        AuslosungsRegel r         => await FindenAsync<Auslosung>(r.AuslosungId),
        AuslosungsErgebnis e      => await FindenAsync<Auslosung>(e.AuslosungId),
        PunkteRegel p             => await FindenAsync<Regelwerk>(p.RegelwerkId),
        EntscheidungsVerfahren v  => await FindenAsync<Regelwerk>(v.RegelwerkId),
        RanglistenEintrag e       => await FindenAsync<Rangliste>(e.RanglisteId),
        LandRanglistenEintrag e   => await FindenAsync<Rangliste>(e.RanglisteId),
        RanglistenAbschnitt a     => await FindenAsync<Rangliste>(a.RanglisteId),
        SpielEreignis e           => await ErgebnisZuAsync(e.SpielId),
        _                         => null
    };

    /// <summary>Die Vorbelegung ist technisch eine Auslosung, gehört aber zur Turnierdefinition.</summary>
    private async ValueTask<object?> VorbelegtesTurnierAsync(Auslosung auslosung)
    {
        var runde = await FindenAsync<TurnierRunde>(auslosung.TurnierRundeId);
        return runde is { PaarungFestVorgegeben: true } ? await FindenAsync<TurnierInstanz>(auslosung.TurnierInstanzId) : null;
    }

    private async ValueTask<object?> ErgebnisZuAsync(int spielId)
    {
        _ergebnisse ??= eintraege.Select(e => e.Entity).OfType<SpielErgebnis>()
            .GroupBy(e => e.SpielId).ToDictionary(g => g.Key, g => (SpielErgebnis?)g.Last());
        if (_ergebnisse.TryGetValue(spielId, out var geladen)) return geladen;

        var abfrage = context.Set<SpielErgebnis>().Where(e => e.SpielId == spielId);
#pragma warning disable S6966 // der synchrone Zweig gehört zu SaveChanges ohne await
        return _ergebnisse[spielId] = asynchron ? await abfrage.FirstOrDefaultAsync(ct) : abfrage.FirstOrDefault();
#pragma warning restore S6966
    }

#pragma warning disable S6966 // wie oben
    private async ValueTask<T?> FindenAsync<T>(int id) where T : class
    {
        // Ist der Elternsatz selbst neu, steht seine Nummer noch nicht am Teil: Er stempelt sich selbst, und jede
        // Suche nach der 0 fragte die Datenbank.
        if (id <= 0) return null;
        return asynchron ? await context.Set<T>().FindAsync([id], ct) : context.Set<T>().Find(id);
    }
#pragma warning restore S6966
}
