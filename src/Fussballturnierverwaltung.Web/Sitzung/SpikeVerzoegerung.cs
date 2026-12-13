using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Spike #789, K3: verzögert jede Abfrage künstlich (Konfiguration <c>Spike:VerzoegerungMs</c>), damit sich
/// ein Abbruch mitten im Laden auslösen lässt.</summary>
public sealed class SpikeVerzoegerung(int millisekunden) : DbCommandInterceptor
{
    /// <summary>Erst nach Migration und Seed, sonst dauerte der Start Minuten.</summary>
    public static bool Aktiv { get; set; }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (Aktiv) await Task.Delay(millisekunden, cancellationToken);
        return result;
    }
}
