using Npgsql;

namespace Fussballturnierverwaltung.Testdaten;

/// <summary>Löscht eine Testdatenbank – gemeinsam für Unit-, GUI- und Web-Tests (#787, #840).</summary>
public static class Datenbankloeschung
{
    public static async Task LoeschenAsync(string grundverbindung, string name)
    {
        try
        {
            await BefehlAsync(grundverbindung, $"DROP DATABASE IF EXISTS {Bezeichner(name)} WITH (FORCE)");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.InsufficientPrivilege)
        {
            // FORCE darf einen Prozess ohne Rolle nicht beenden – einen Autovacuum-Worker in der frischen Datenbank oder
            // eine Verbindung im Aufbau („keine Berechtigung, um Prozess zu beenden“, #787). Ohne FORCE beendet
            // PostgreSQL Autovacuum selbst und wartet bis zu 5 s, bis die übrigen Verbindungen weg sind.
            await OhneForceAsync(grundverbindung, name);
        }
    }

    /// <summary>Scheitert, solange noch jemand mit der Datenbank verbunden ist.</summary>
    public static Task OhneForceAsync(string grundverbindung, string name) =>
        BefehlAsync(grundverbindung, $"DROP DATABASE IF EXISTS {Bezeichner(name)}");

    /// <summary>Ohne Zeitlimit: <c>DROP DATABASE</c> erklärt die Datenbank zuerst für ungültig und wartet dann auf
    /// einen Checkpoint, der unter Last über 30 s dauern kann. Bricht Npgsql dort ab, bleibt sie ungültig liegen (#787).</summary>
    private static async Task BefehlAsync(string grundverbindung, string sql)
    {
        await using var verbindung = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(grundverbindung) { Database = "postgres", Pooling = false }.ConnectionString);
        await verbindung.OpenAsync();
        await using var befehl = new NpgsqlCommand(sql, verbindung) { CommandTimeout = 0 };
        await befehl.ExecuteNonQueryAsync();
    }

    private static string Bezeichner(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";
}
