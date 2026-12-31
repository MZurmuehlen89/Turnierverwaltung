using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz;

/// <summary>Setzt „angelegt“ und „geändert“ beim Speichern (#660). Der DbContext hängt ihn hinter die Interceptoren aus
/// der Registrierung: Die <see cref="Turniersperre"/> prüft so nur, was der Benutzer selbst geändert hat.</summary>
internal sealed class Protokollstempel(IAktuellerBenutzer benutzer, TimeProvider zeit) : SaveChangesInterceptor
{
    private static readonly string[] _stempelfelder =
    [
        nameof(ProtokollierteEntitaet.AngelegtAm), nameof(ProtokollierteEntitaet.AngelegtVonNummer),
        nameof(ProtokollierteEntitaet.GeaendertAm), nameof(ProtokollierteEntitaet.GeaendertVonNummer)
    ];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        // Ohne await im Weg ist der ValueTask schon abgeschlossen.
        StempelnAsync(eventData.Context!, asynchron: false, CancellationToken.None).GetAwaiter().GetResult();
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        await StempelnAsync(eventData.Context!, asynchron: true, cancellationToken);
        return result;
    }

    private async ValueTask StempelnAsync(DbContext context, bool asynchron, CancellationToken ct)
    {
        var eintraege = context.ChangeTracker.Entries().ToList();
        var geaenderte = Geaenderte(eintraege);
        if (geaenderte.Count == 0) return;

        var stand = Stand(context);
        foreach (var eintrag in geaenderte)
            Selbst(eintrag, stand);

        // Die App selbst (Seed, Web-Server) ändert Teile, ohne dass das Ganze als von jemandem geändert gilt.
        if (stand.Nummer is null) return;
        await HauptsaetzeStempelnAsync(new Hauptdatensaetze(context, eintraege, asynchron, ct), geaenderte, stand, ct);
    }

    /// <summary>Was wirklich neu, gelöscht oder geändert ist. Ohne neuen Wert bleibt auch die Angabe stehen.</summary>
    private static List<EntityEntry> Geaenderte(List<EntityEntry> eintraege)
    {
        var geaenderte = new List<EntityEntry>();
        foreach (var eintrag in eintraege)
        {
            if (eintrag.State is EntityState.Added or EntityState.Deleted || (eintrag.State == EntityState.Modified && WirklichGeaendert(eintrag)))
                geaenderte.Add(eintrag);
            else if (eintrag.State == EntityState.Modified)
                Behalten(eintrag, _stempelfelder);
        }
        return geaenderte;
    }

    private static async ValueTask HauptsaetzeStempelnAsync(
        Hauptdatensaetze hauptsaetze, List<EntityEntry> geaenderte, (DateTime Zeit, int? Nummer) stand, CancellationToken ct)
    {
        foreach (var eintrag in geaenderte)
            await foreach (var haupt in hauptsaetze.ZuAsync(eintrag).WithCancellation(ct))
                // Runden und Lostöpfe liegen nur auf dem Weg nach oben.
                if (haupt.Entity is ProtokollierteEntitaet && haupt.State is EntityState.Unchanged or EntityState.Modified)
                    Geaendert(haupt, stand);
    }

    private (DateTime Zeit, int? Nummer) Stand(DbContext context)
    {
        var app = (context as TurnierverwaltungDbContext)?.OhneBenutzer == true || benutzer.Aktuell.Art == BenutzerArt.Server;
        return (AufMikrosekunden(zeit.GetUtcNow().UtcDateTime),
                app ? null : benutzer.Aktuell.KontoId ?? ProtokollierteEntitaet.ADMINISTRATOR_NUMMER);
    }

    /// <summary>Genauer speichert PostgreSQL nicht. Ohne das Kürzen wiche der gerade gestempelte Wert vom neu geladenen ab,
    /// und der Vergleich beider meldete einen fremden Stand (#656).</summary>
    private static DateTime AufMikrosekunden(DateTime zeitpunkt) =>
        zeitpunkt.AddTicks(-(zeitpunkt.Ticks % TimeSpan.TicksPerMicrosecond));

    private static void Selbst(EntityEntry eintrag, (DateTime Zeit, int? Nummer) stand)
    {
        if (eintrag.Entity is not ProtokollierteEntitaet entitaet) return;
        if (eintrag.State == EntityState.Added)
        {
            // Auch bei Kopien und Importen: Mitgebrachte Angaben gelten nie.
            (entitaet.AngelegtAm, entitaet.AngelegtVonNummer) = (stand.Zeit, stand.Nummer);
            DateTime? geaendert = stand.Nummer is null ? null : stand.Zeit;
            (entitaet.GeaendertAm, entitaet.GeaendertVonNummer) = (geaendert, stand.Nummer);
        }
        else if (eintrag.State == EntityState.Modified)
        {
            if (stand.Nummer is null) Behalten(eintrag, _stempelfelder);
            else Geaendert(eintrag, stand);
        }
    }

    private static void Geaendert(EntityEntry eintrag, (DateTime Zeit, int? Nummer) stand)
    {
        // Update() eines losgelösten Objekts schriebe sonst seine leere Anlage über die gespeicherte.
        Behalten(eintrag, _stempelfelder[..2]);
        eintrag.Property(nameof(ProtokollierteEntitaet.GeaendertAm)).CurrentValue = stand.Zeit;
        eintrag.Property(nameof(ProtokollierteEntitaet.GeaendertVonNummer)).CurrentValue = stand.Nummer;
    }

    private static void Behalten(EntityEntry eintrag, IEnumerable<string> felder)
    {
        if (eintrag.Entity is not ProtokollierteEntitaet) return;
        foreach (var feld in felder)
            eintrag.Property(feld).IsModified = false;
    }

    /// <summary><c>Update()</c> markiert jede Spalte als geändert, auch ohne neuen Wert.</summary>
    private static bool WirklichGeaendert(EntityEntry eintrag) => eintrag.Properties.Any(p =>
        p.IsModified && !_stempelfelder.Contains(p.Metadata.Name) && !NurTechnisch(eintrag, p)
        && !p.Metadata.GetValueComparer().Equals(p.CurrentValue, p.OriginalValue));

    /// <summary>Den Zufallswert der Teamstärken legt erst die Durchführung fest, niemand hat das Turnier bearbeitet.</summary>
    private static bool NurTechnisch(EntityEntry eintrag, PropertyEntry feld) =>
        eintrag.Entity is TurnierInstanz && feld.Metadata.Name == nameof(TurnierInstanz.StaerkeSeed);
}
