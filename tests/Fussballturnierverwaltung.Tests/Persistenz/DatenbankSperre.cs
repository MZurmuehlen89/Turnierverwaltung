using Npgsql;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Hält eine Sperre auf eine Datenbank, bis sie freigegeben wird (#787): Eine zweite Sitzung kommentiert die
/// Datenbank in einer offenen Transaktion. <c>DROP</c>, <c>RENAME</c> und <c>CREATE … TEMPLATE</c> warten so lange –
/// derselbe Zustand wie ein <c>DROP</c>, das auf einen langen Checkpoint wartet, aber planbar.</summary>
public sealed class DatenbankSperre : IAsyncDisposable
{
    private static readonly TimeSpan _hoechstensWarten = TimeSpan.FromSeconds(30);

    private readonly string _verwaltung;
    private readonly NpgsqlConnection _verbindung;
    private readonly NpgsqlTransaction _transaktion;

    private DatenbankSperre(string verwaltung, NpgsqlConnection verbindung, NpgsqlTransaction transaktion) =>
        (_verwaltung, _verbindung, _transaktion) = (verwaltung, verbindung, transaktion);

    public static async Task<DatenbankSperre> SetzenAsync(string grundverbindung, string datenbank)
    {
        var verwaltung = new NpgsqlConnectionStringBuilder(grundverbindung) { Database = "postgres", Pooling = false }.ConnectionString;
        var verbindung = new NpgsqlConnection(verwaltung);
        try
        {
            await verbindung.OpenAsync();
            var transaktion = await verbindung.BeginTransactionAsync();
            await using var befehl = new NpgsqlCommand(
                $"COMMENT ON DATABASE \"{datenbank}\" IS 'gesperrt (#787)'", verbindung, transaktion);
            await befehl.ExecuteNonQueryAsync();
            return new DatenbankSperre(verwaltung, verbindung, transaktion);
        }
        catch
        {
            await verbindung.DisposeAsync();
            throw;
        }
    }

    /// <summary>Wartet, bis eine Sitzung mit einem Befehl, der so beginnt, an einer Sperre hängt. Eigene Verbindung:
    /// In der Transaktion der Sperre bliebe <c>pg_stat_activity</c> auf dem Stand ihrer ersten Abfrage stehen. Aus dem
    /// gemerkten Text, denn <c>ConnectionString</c> einer offenen Verbindung enthält kein Kennwort mehr.</summary>
    public async Task WartenBisBlockiertAsync(string befehlsanfang)
    {
        var bis = DateTime.UtcNow + _hoechstensWarten;
        await using var beobachter = new NpgsqlConnection(_verwaltung);
        await beobachter.OpenAsync();
        await using var befehl = new NpgsqlCommand(
            "SELECT COUNT(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND query LIKE @anfang", beobachter);
        befehl.Parameters.AddWithValue("anfang", befehlsanfang + "%");
        while ((long)(await befehl.ExecuteScalarAsync())! == 0)
        {
            if (DateTime.UtcNow > bis)
                throw new TimeoutException($"Kein „{befehlsanfang}…“ wartet auf die Sperre.");
            await Task.Delay(50);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _transaktion.RollbackAsync();
        await _transaktion.DisposeAsync();
        await _verbindung.DisposeAsync();
    }
}
