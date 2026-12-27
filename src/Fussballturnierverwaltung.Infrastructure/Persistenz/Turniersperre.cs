using System.Data.Common;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz;

/// <summary>Das zweite Netz unter den Diensten (#659), für Benutzer, die in einzelnen Turnieren schreiben dürfen: Gespeichert
/// wird nur, was zu einem Turnier gehört, in dem sie das Recht dazu haben. Greift, wenn ein Dienst seine Prüfung vergisst
/// oder zu viel ändert. Was keinem Turnier gehört (Stammdaten, Benutzer), ist immer gesperrt.</summary>
public sealed class Turniersperre(IAktuellerBenutzer benutzer, ILogger<Turniersperre> logger) : SaveChangesInterceptor, IDbCommandInterceptor
{
    /// <summary>Was sich beim Eintragen eines Ergebnisses ändert; Folgerunde, Finale und Turnierbaum ziehen nach.</summary>
    private static readonly HashSet<Type> _beimEintragen =
        [typeof(Spiel), typeof(SpielErgebnis), typeof(SpielEreignis), typeof(TurnierBaum), typeof(TurnierBaumKnoten)];

    // ── SaveChanges ────────────────────────────────

    /// <summary>Die Prüfung fragt bei Bedarf die Datenbank; die App speichert durchgehend asynchron.</summary>
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result) =>
        benutzer.Aktuell.IstAdministrator ? result : throw new NotSupportedException("Mit begrenzten Rechten nur über SaveChangesAsync speichern.");

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is TurnierverwaltungDbContext context && !benutzer.Aktuell.IstAdministrator)
            await PruefenAsync(context, cancellationToken);
        return result;
    }

    private async Task PruefenAsync(TurnierverwaltungDbContext context, CancellationToken ct)
    {
        var eintraege = context.ChangeTracker.Entries().ToList();
        var geaenderte = eintraege.Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToList();
        if (geaenderte.Count == 0) return;

        foreach (var (eintrag, turniere) in await new Turnierzugehoerigkeit(context, eintraege).ErmittelnAsync(geaenderte, ct))
        {
            var noetig = turniere.Count == 0 ? Berechtigung.StammdatenVerwalten : NoetigesRecht(eintrag);
            if (turniere.Count == 0 || !turniere.All(t => t is int turnier && benutzer.Aktuell.Darf(noetig, turnier)))
                throw Abgewiesen(noetig, $"{eintrag.State} {eintrag.Metadata.ClrType.Name}");
        }
    }

    private static Berechtigung NoetigesRecht(EntityEntry eintrag) => eintrag.Entity switch
    {
        TurnierInstanz   => NurVerwaltung(eintrag) ? Berechtigung.TurniereVerwalten : Berechtigung.TurniereBearbeiten,
        Turnierzuordnung => BetrifftLeitung(eintrag) ? Berechtigung.TurnierleitungZuordnen : Berechtigung.HelferZuordnen,
        _                => _beimEintragen.Contains(eintrag.Metadata.ClrType) ? Berechtigung.ErgebnisseEintragen : Berechtigung.TurniereBearbeiten
    };

    /// <summary>Anlegen, Löschen und der Wechsel von oder zur Vorlage.</summary>
    private static bool NurVerwaltung(EntityEntry eintrag) =>
        eintrag.State != EntityState.Modified || AltOderNeu(eintrag, nameof(TurnierInstanz.Status), TurnierStatus.Vorlage);

    /// <summary>Auch wenn ein anderer den Benutzer zur Turnierleitung gemacht hat, nachdem der Dienst geprüft hat.</summary>
    private static bool BetrifftLeitung(EntityEntry eintrag) =>
        AltOderNeu(eintrag, nameof(Turnierzuordnung.Gruppe), Benutzergruppe.Turnierleitung);

    private static bool AltOderNeu<T>(EntityEntry eintrag, string eigenschaft, T wert)
    {
        var werte = eintrag.Property(eigenschaft);
        return Equals(werte.CurrentValue, wert) || (eintrag.State != EntityState.Added && Equals(werte.OriginalValue, wert));
    }

    // ── ExecuteDelete, ExecuteUpdate, ExecuteSql ───

    InterceptionResult<int> IDbCommandInterceptor.NonQueryExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    {
        MassenaenderungPruefen(eventData.Context);
        return result;
    }

    ValueTask<InterceptionResult<int>> IDbCommandInterceptor.NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken)
    {
        MassenaenderungPruefen(eventData.Context);
        return new(result);
    }

    /// <summary>Welche Zeilen ein solcher Befehl trifft, ist ihm nicht anzusehen: Das Repository muss vorher sagen, in welchem
    /// Turnier es löscht.</summary>
    private void MassenaenderungPruefen(DbContext? context)
    {
        if (benutzer.Aktuell.IstAdministrator) return;
        if ((context as TurnierverwaltungDbContext)?.LoeschtInTurnier is int turnier && benutzer.Aktuell.Darf(Berechtigung.ErgebnisseEintragen, turnier))
            return;
        throw Abgewiesen(Berechtigung.TurniereBearbeiten, "Massenänderung");
    }

    private KeinZugriffException Abgewiesen(Berechtigung noetig, string was)
    {
        logger.LogWarning("Das zweite Netz hat eine Änderung abgewiesen ({Was}, nötig: {Berechtigung}). Dem Dienst davor fehlt eine Prüfung.", was, noetig);
        return KeinZugriffException.Fuer(noetig);
    }
}
