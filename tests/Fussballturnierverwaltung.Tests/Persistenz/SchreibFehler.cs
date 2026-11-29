using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Lässt gegen eine echte Datenbank einen bestimmten Schreibschritt scheitern (#740). Gezählt werden
/// Schreibbefehle (auch <c>ExecuteDelete</c>, das an <see cref="SpeicherFehler"/> vorbeiläuft) und Commits.</summary>
internal sealed class SchreibFehler : DbCommandInterceptor, IDbTransactionInterceptor
{
    public const string MELDUNG = "Schreiben scheitert (Test)";

    private int? _verbleibend;

    /// <summary>Der <paramref name="schritt"/>-te Schreibschritt ab jetzt scheitert, die davor und danach gehen durch.</summary>
    public void Ausloesen(int schritt) => _verbleibend = schritt;

    public void Abschalten() => _verbleibend = null;

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        BefehlZaehlen(command);
        return ValueTask.FromResult(result);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        BefehlZaehlen(command);
        return ValueTask.FromResult(result);
    }

    public ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction, TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        SchrittZaehlen();
        return ValueTask.FromResult(result);
    }

    private void BefehlZaehlen(DbCommand befehl)
    {
        if (!befehl.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)) SchrittZaehlen();
    }

    private void SchrittZaehlen()
    {
        if (_verbleibend is null || --_verbleibend > 0) return;
        _verbleibend = null;
        throw new InvalidOperationException(MELDUNG);
    }
}
