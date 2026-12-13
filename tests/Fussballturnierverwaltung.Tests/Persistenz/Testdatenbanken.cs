using System.Globalization;
using System.Text.RegularExpressions;
using Npgsql;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Namen und Löschen der Datenbanken, die die PostgreSQL-Tests selbst anlegen (#787). Der Name trägt den
/// Anlagezeitpunkt (UTC): Bricht ein Testprozess ab, bevor er aufräumt, erkennt ein späterer Lauf den Rest am Alter.</summary>
public static partial class Testdatenbanken
{
    public const string UNITTEST = "turnierverwaltung_unittest_";
    public const string FREMD = "tv_fremd_";

    /// <summary>Kein Testlauf hält eine Datenbank so lange; ältere sind Reste abgebrochener Läufe.</summary>
    public static readonly TimeSpan Restalter = TimeSpan.FromHours(2);

    private const string ZEITFORMAT = "yyyyMMddHHmmss";
    private static readonly string[] _praefixe = [UNITTEST, FREMD];

    /// <summary>Präfix, Zeitstempel und 16 Zeichen einer GUID – unter der Grenze von 63 Zeichen für Bezeichner.</summary>
    public static string NeuerName(string praefix, DateTime jetztUtc) =>
        $"{praefix}{jetztUtc.ToString(ZEITFORMAT, CultureInfo.InvariantCulture)}_{Guid.NewGuid().ToString("N")[..16]}";

    /// <summary>Ein Name aus <see cref="NeuerName"/>, der älter als <see cref="Restalter"/> ist. Namen ohne
    /// Zeitstempel (vor #787 angelegt) zählen nie dazu.</summary>
    public static bool IstAlterRest(string name, DateTime jetztUtc)
    {
        var treffer = TestdatenbankName().Match(name);
        return treffer.Success
            && _praefixe.Contains(treffer.Groups["praefix"].Value)
            && DateTime.TryParseExact(treffer.Groups["zeit"].Value, ZEITFORMAT, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var angelegt)
            && jetztUtc - angelegt > Restalter;
    }

    public static async Task LoeschenAsync(string grundverbindung, string name)
    {
        try
        {
            await LoeschbefehlAsync(grundverbindung, $"DROP DATABASE IF EXISTS {Bezeichner(name)} WITH (FORCE)");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.InsufficientPrivilege)
        {
            // FORCE darf einen Prozess ohne Rolle nicht beenden – einen Autovacuum-Worker in der frischen Datenbank oder
            // eine Verbindung im Aufbau („keine Berechtigung, um Prozess zu beenden“, #787). Ohne FORCE beendet
            // PostgreSQL Autovacuum selbst und wartet bis zu 5 s, bis die übrigen Verbindungen weg sind.
            await LoeschbefehlAsync(grundverbindung, $"DROP DATABASE IF EXISTS {Bezeichner(name)}");
        }
    }

    /// <summary>Löscht Reste abgebrochener Läufe (<see cref="IstAlterRest"/>). Ohne FORCE: Eine Datenbank, mit der
    /// noch jemand verbunden ist, bleibt stehen.</summary>
    public static async Task AlteResteLoeschenAsync(string grundverbindung, DateTime jetztUtc)
    {
        foreach (var name in (await NamenAsync(grundverbindung)).Where(n => IstAlterRest(n, jetztUtc)))
        {
            try
            {
                await LoeschbefehlAsync(grundverbindung, $"DROP DATABASE IF EXISTS {Bezeichner(name)}");
            }
            catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.ObjectInUse or PostgresErrorCodes.InsufficientPrivilege)
            {
                // Noch in Benutzung – ein späterer Lauf versucht es wieder. Oder die Datenbank gehört einer anderen
                // Anmeldung: Deren Läufe räumen sie selbst auf.
            }
        }
    }

    /// <summary>Ohne Zeitlimit: <c>DROP DATABASE</c> erklärt die Datenbank zuerst für ungültig und wartet dann auf
    /// einen Checkpoint, der unter Last über 30 s dauern kann. Bricht Npgsql dort ab, bleibt sie ungültig liegen (#787).</summary>
    private static async Task LoeschbefehlAsync(string grundverbindung, string sql)
    {
        await using var verbindung = await VerwaltungOeffnenAsync(grundverbindung);
        await using var befehl = new NpgsqlCommand(sql, verbindung) { CommandTimeout = 0 };
        await befehl.ExecuteNonQueryAsync();
    }

    public static async Task<bool> GibtEsAsync(string grundverbindung, string name) =>
        (await NamenAsync(grundverbindung)).Contains(name);

    private static async Task<List<string>> NamenAsync(string grundverbindung)
    {
        await using var verbindung = await VerwaltungOeffnenAsync(grundverbindung);
        await using var befehl = new NpgsqlCommand("SELECT datname FROM pg_database", verbindung);
        List<string> namen = [];
        await using var leser = await befehl.ExecuteReaderAsync();
        while (await leser.ReadAsync())
            namen.Add(leser.GetString(0));
        return namen;
    }

    private static async Task<NpgsqlConnection> VerwaltungOeffnenAsync(string grundverbindung)
    {
        var verbindung = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(grundverbindung) { Database = "postgres", Pooling = false }.ConnectionString);
        await verbindung.OpenAsync();
        return verbindung;
    }

    private static string Bezeichner(string name) => "\"" + name.Replace("\"", "\"\"") + "\"";

    [GeneratedRegex(@"^(?<praefix>.+_)(?<zeit>\d{14})_[0-9a-f]{16}$")]
    private static partial Regex TestdatenbankName();
}
