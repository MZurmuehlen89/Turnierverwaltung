using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Lässt einen bestimmten Speichervorgang mit einer <see cref="DbUpdateException"/> scheitern (#713, #739).</summary>
internal sealed class SpeicherFehler : SaveChangesInterceptor
{
    public const string MELDUNG = "Speichern scheitert (Test)";

    private int? _verbleibend;

    /// <summary>Der <paramref name="speichervorgang"/>-te Aufruf ab jetzt scheitert, die davor und danach gehen durch.</summary>
    public void Ausloesen(int speichervorgang = 1) => _verbleibend = speichervorgang;

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (_verbleibend is null || --_verbleibend > 0)
            return base.SavingChangesAsync(eventData, result, cancellationToken);

        _verbleibend = null;
        throw new DbUpdateException(MELDUNG);
    }
}
