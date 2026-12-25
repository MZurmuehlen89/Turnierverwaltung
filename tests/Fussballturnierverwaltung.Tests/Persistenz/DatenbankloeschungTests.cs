using FluentAssertions;
using Fussballturnierverwaltung.Testdaten;
using Npgsql;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#840: Die Testdatenbank der GUI- und Web-Tests wird auch dann gelöscht, wenn gerade ein Autovacuum-Worker
/// in ihr arbeitet. <c>DROP … WITH (FORCE)</c> scheitert dann ohne Superuser-Rechte mit 42501.</summary>
public sealed class DatenbankloeschungTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private static readonly TimeSpan _hoechstensWarten = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task DisposeAsync_WaehrendAutovacuumLaeuft_LoeschtDieDatenbank()
    {
        datenbank.VerfuegbarOderUeberspringen();
        Assert.SkipWhen(await LesenAsync<bool>("SELECT rolsuper FROM pg_roles WHERE rolname = current_user"),
            "Ein Superuser (CI) darf den Autovacuum-Worker beenden, der Fehler tritt dort nicht auf.");
        var testDatenbank = new TestDatenbank("tv_loeschung_", datenbank.Grundverbindung);
        await AusfuehrenAsync("postgres", $"CREATE DATABASE \"{testDatenbank.Name}\"");
        try
        {
            await AutovacuumBeschaeftigenAsync(testDatenbank.Name);
            Assert.SkipUnless(await WorkerAbwartenAsync(testDatenbank.Name), "Autovacuum kam nicht in die Datenbank.");

            await testDatenbank.DisposeAsync();

            (await Testdatenbanken.GibtEsAsync(datenbank.Grundverbindung, testDatenbank.Name)).Should().BeFalse();
        }
        finally
        {
            await Testdatenbanken.LoeschenAsync(datenbank.Grundverbindung, testDatenbank.Name);
        }
    }

    /// <summary>Viele tote Zeilen und eine starke Bremse: Der Worker kommt sofort dran und bleibt minutenlang.</summary>
    private Task AutovacuumBeschaeftigenAsync(string name) => AusfuehrenAsync(name, """
        CREATE TABLE t (id int, x text) WITH (autovacuum_vacuum_threshold = 0, autovacuum_vacuum_scale_factor = 0,
            autovacuum_vacuum_cost_delay = 100, autovacuum_vacuum_cost_limit = 1);
        INSERT INTO t SELECT g, repeat('x', 500) FROM generate_series(1, 50000) g;
        UPDATE t SET x = x || 'y';
        """);

    /// <summary>Niemand sonst kennt die Datenbank: Ein Prozess in ihr ist der Autovacuum-Worker.</summary>
    private async Task<bool> WorkerAbwartenAsync(string name)
    {
        var bis = DateTime.UtcNow + _hoechstensWarten;
        while (DateTime.UtcNow < bis)
        {
            if (await LesenAsync<long>($"SELECT count(*) FROM pg_stat_activity WHERE datname = '{name}'") > 0)
                return true;
            await Task.Delay(200);
        }

        return false;
    }

    private async Task AusfuehrenAsync(string name, string sql)
    {
        await using var verbindung = await OeffnenAsync(name);
        await using var befehl = new NpgsqlCommand(sql, verbindung);
        await befehl.ExecuteNonQueryAsync();
    }

    private async Task<T> LesenAsync<T>(string sql)
    {
        await using var verbindung = await OeffnenAsync("postgres");
        await using var befehl = new NpgsqlCommand(sql, verbindung);
        return (T)(await befehl.ExecuteScalarAsync())!;
    }

    private async Task<NpgsqlConnection> OeffnenAsync(string name)
    {
        var verbindung = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(datenbank.Grundverbindung) { Database = name, Pooling = false }.ConnectionString);
        await verbindung.OpenAsync();
        return verbindung;
    }
}
