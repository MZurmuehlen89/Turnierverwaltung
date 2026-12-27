using Fussballturnierverwaltung.Domain;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Fussballturnierverwaltung.Infrastructure.Zugaenge;

/// <summary>Zu welchen Turnieren ein Datensatz gehört (#659). Es zählt jeder Fremdschlüssel, der in ein Turnier führt, mit
/// altem und neuem Wert: Ein Spiel des eigenen Turniers darf auch nicht auf eine fremde Runde zeigen.</summary>
public sealed class Turnierzugehoerigkeit
{
    private const string TURNIER_ID = nameof(TurnierRunde.TurnierInstanzId);

    private readonly record struct Verweis(Type Typ, int Id);

    private readonly TurnierverwaltungDbContext _context;
    private readonly HashSet<Type> _turnierTypen;
    private readonly Dictionary<Verweis, EntityEntry> _geladene;

    /// <param name="eintraege">Alles, was der Kontext kennt; nur für den Rest wird die Datenbank gefragt.</param>
    public Turnierzugehoerigkeit(TurnierverwaltungDbContext context, IEnumerable<EntityEntry> eintraege)
    {
        _context = context;
        _turnierTypen = TurnierTypen(context.Model);
        _geladene = eintraege.Where(e => _turnierTypen.Contains(e.Metadata.ClrType)).ToDictionary(e => new Verweis(e.Metadata.ClrType, IdVon(e)));
    }

    /// <summary>Das Turnier und alles, was über Fremdschlüssel daran hängt. Der Rest gehört zu keinem Turnier.</summary>
    public static HashSet<Type> TurnierTypen(IModel modell)
    {
        var typen = new HashSet<Type> { typeof(TurnierInstanz) };
        int vorher;
        do
        {
            vorher = typen.Count;
            typen.UnionWith(modell.GetEntityTypes()
                .Where(t => t.GetForeignKeys().Any(f => typen.Contains(f.PrincipalEntityType.ClrType))).Select(t => t.ClrType));
        }
        while (typen.Count > vorher);
        return typen;
    }

    /// <summary>Je Eintrag seine Turniere; null steht für eines, das es nicht gibt oder das der Benutzer nicht sieht. Leer:
    /// Der Eintrag gehört zu keinem Turnier.</summary>
    public async Task<IReadOnlyList<(EntityEntry Eintrag, IReadOnlyList<int?> Turniere)>> ErmittelnAsync(
        IEnumerable<EntityEntry> eintraege, CancellationToken ct)
    {
        var ziele = eintraege.Select(e => (Eintrag: e, Ziele: Verweise(e).Select(Aufsteigen).Distinct().ToList())).ToList();
        var turniere = await NachladenAsync(ziele.SelectMany(z => z.Ziele).Where(z => z.Typ != typeof(TurnierInstanz)).Distinct(), ct);
        return [.. ziele.Select(z => (z.Eintrag, (IReadOnlyList<int?>)[.. z.Ziele.Select(Turnier)]))];

        int? Turnier(Verweis ziel) =>
            ziel.Typ == typeof(TurnierInstanz) ? ziel.Id : turniere.TryGetValue(ziel, out int turnier) ? turnier : null;
    }

    // ── Im Kontext ─────────────────────────────────

    private IEnumerable<Verweis> Verweise(EntityEntry eintrag)
    {
        if (eintrag.Entity is TurnierInstanz) yield return new(typeof(TurnierInstanz), IdVon(eintrag));
        foreach (var schluessel in eintrag.Metadata.GetForeignKeys().Where(InEinTurnier))
        {
            var wert = eintrag.Property(schluessel.Properties[0]);
            if (wert.CurrentValue is int neu) yield return new(schluessel.PrincipalEntityType.ClrType, neu);
            if (eintrag.State != EntityState.Added && wert.OriginalValue is int alt) yield return new(schluessel.PrincipalEntityType.ClrType, alt);
        }
    }

    /// <summary>Vom Lostopf über die Auslosung zum Turnier, soweit der Kontext den Weg kennt.</summary>
    private Verweis Aufsteigen(Verweis verweis)
    {
        while (verweis.Typ != typeof(TurnierInstanz) && _geladene.TryGetValue(verweis, out var eintrag))
        {
            var schluessel = eintrag.Metadata.GetForeignKeys().Where(f => f.IsRequired && InEinTurnier(f))
                .OrderByDescending(f => f.Properties[0].Name == TURNIER_ID).First();
            verweis = new(schluessel.PrincipalEntityType.ClrType, (int)eintrag.Property(schluessel.Properties[0]).CurrentValue!);
        }
        return verweis;
    }

    private bool InEinTurnier(IReadOnlyForeignKey schluessel) => _turnierTypen.Contains(schluessel.PrincipalEntityType.ClrType);

    /// <summary>Bei neuen Datensätzen die vorläufige Id, mit der auch ihre Fremdschlüssel arbeiten.</summary>
    private static int IdVon(EntityEntry eintrag) => (int)eintrag.Property(nameof(BasisEntitaet.Id)).CurrentValue!;

    // ── Aus der Datenbank ──────────────────────────

    private async Task<Dictionary<Verweis, int>> NachladenAsync(IEnumerable<Verweis> verweise, CancellationToken ct)
    {
        var turniere = new Dictionary<Verweis, int>();
        foreach (var gruppe in verweise.GroupBy(v => v.Typ, v => v.Id))
            foreach (var paar in await Abfrage(gruppe.Key, [.. gruppe]).ToListAsync(ct))
                turniere.Add(new(gruppe.Key, paar.Id), paar.TurnierId);
        return turniere;
    }

    private sealed record Paar(int Id, int TurnierId);

    private IQueryable<Paar> Abfrage(Type typ, List<int> ids) => typ.Name switch
    {
        nameof(TurnierRunde)      => _context.TurnierRunden.Where(r => ids.Contains(r.Id)).Select(r => new Paar(r.Id, r.TurnierInstanzId)),
        nameof(Spiel)             => _context.Spiele.Where(s => ids.Contains(s.Id)).Select(s => new Paar(s.Id, s.TurnierInstanzId)),
        nameof(Auslosung)         => _context.Auslosungen.Where(a => ids.Contains(a.Id)).Select(a => new Paar(a.Id, a.TurnierInstanzId)),
        nameof(Lostopf)           => _context.Lostoepfe.Where(l => ids.Contains(l.Id)).Select(l => new Paar(l.Id, l.Auslosung.TurnierInstanzId)),
        nameof(Uebergangsregel)   => _context.Uebergangsregeln.Where(u => ids.Contains(u.Id)).Select(u => new Paar(u.Id, u.ZielRunde.TurnierInstanzId)),
        nameof(TurnierBaum)       => _context.TurnierBaeume.Where(b => ids.Contains(b.Id)).Select(b => new Paar(b.Id, b.TurnierInstanzId)),
        nameof(TurnierBaumKnoten) => _context.TurnierBaumKnotenMenge.Where(k => ids.Contains(k.Id)).Select(k => new Paar(k.Id, k.TurnierBaum.TurnierInstanzId)),
        _                         => throw new InvalidOperationException($"Für {typ.Name} ist der Weg zum Turnier nicht hinterlegt.")
    };
}
