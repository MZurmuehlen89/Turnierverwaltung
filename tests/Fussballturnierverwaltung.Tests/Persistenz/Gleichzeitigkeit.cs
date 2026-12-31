using FluentAssertions;
using Npgsql;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Stellt Gleichzeitigkeit her, statt auf sie zu hoffen (#866): Eine dritte Verbindung sperrt eine Tabelle gegen
/// Schreiben (Lesen geht), beide Vorgänge laufen an, und erst wenn beide an einer Sperre hängen, gibt sie frei.</summary>
internal static class Gleichzeitigkeit
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task GleichzeitigAsync(this PostgresDatenbank datenbank, string tabelle, Func<Task> erster, Func<Task> zweiter)
    {
        await using var schranke = new NpgsqlConnection(datenbank.Verbindung);
        await schranke.OpenAsync(Ct);
        await using var transaktion = await schranke.BeginTransactionAsync(Ct);
        await using (var sperren = new NpgsqlCommand($"LOCK TABLE \"{tabelle}\" IN SHARE MODE", schranke))
            await sperren.ExecuteNonQueryAsync(Ct);

        var vorgaenge = Task.WhenAll(Task.Run(erster, Ct), Task.Run(zweiter, Ct));
        await datenbank.WarteAufSperreAsync(2, vorgaenge);
        await transaktion.CommitAsync(Ct);
        await vorgaenge;
    }

    /// <summary>Wartet, bis <paramref name="anzahl"/> Verbindungen an einer Sperre hängen. Beobachtet auf eigener
    /// Verbindung ohne Transaktion: Darin bliebe <c>pg_stat_activity</c> stehen.</summary>
    public static async Task WarteAufSperreAsync(this PostgresDatenbank datenbank, int anzahl, Task vorgaenge)
    {
        await using var beobachter = new NpgsqlConnection(datenbank.Verbindung);
        await beobachter.OpenAsync(Ct);
        await using var wartende = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'", beobachter);

        var frist = DateTime.UtcNow.AddSeconds(20);
        while ((long)(await wartende.ExecuteScalarAsync(Ct))! < anzahl)
        {
            // Ein Vorgang ist fertig, ohne zu warten: seinen Fehler zeigen, sonst den der Frist
            if (vorgaenge.IsCompleted) await vorgaenge;
            DateTime.UtcNow.Should().BeBefore(frist, "{0} Verbindung(en) sollen an einer Sperre warten", anzahl);
            await Task.Delay(20, Ct);
        }
    }
}
