using System.Data.Common;
using Fussballturnierverwaltung.Application.Zugaenge;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz;

/// <summary>Hält Benutzer, die nur lesen dürfen, vom Schreiben ab (#658 K8), an einer Stelle statt in jedem Dienst. Zwei
/// Ebenen: Die Datenbank selbst lehnt es ab (<see cref="Verbindung"/>), was immer der Code tut. Davor sagt diese Sperre
/// verständlich, warum; sonst stünde auf der Seite die englische Meldung von PostgreSQL.</summary>
public sealed class NurLesenSperre(ILogger<NurLesenSperre> logger) : SaveChangesInterceptor, IDbCommandInterceptor
{
    private const string OPTION = "-c default_transaction_read_only=on";

    /// <summary>Dieselbe Verbindung, auf der PostgreSQL jede Änderung ablehnt. Die andere Zeichenfolge gibt ihr auch einen
    /// eigenen Verbindungspool.</summary>
    public static string Verbindung(string verbindung)
    {
        var angaben = new NpgsqlConnectionStringBuilder(verbindung);
        angaben.Options = string.IsNullOrWhiteSpace(angaben.Options) ? OPTION : $"{angaben.Options} {OPTION}";
        return angaben.ConnectionString;
    }

    // ── SaveChanges ────────────────────────────────

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        // Ohne Änderungen schreibt SaveChanges nichts
        if (eventData.Context?.ChangeTracker.HasChanges() == true) throw Abgewiesen();
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
        new(SavingChanges(eventData, result));

    // ── ExecuteDelete, ExecuteUpdate, ExecuteSql ───

    InterceptionResult<int> IDbCommandInterceptor.NonQueryExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result) => throw Abgewiesen();

    ValueTask<InterceptionResult<int>> IDbCommandInterceptor.NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken) =>
        throw Abgewiesen();

    private KeinZugriffException Abgewiesen()
    {
        logger.LogWarning("Ein Zugang, der nur lesen darf, wollte etwas ändern; abgewiesen.");
        return new KeinZugriffException(KeinZugriffException.NUR_LESEN);
    }
}
