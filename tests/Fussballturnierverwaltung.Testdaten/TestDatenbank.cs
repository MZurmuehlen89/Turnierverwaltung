using Npgsql;

namespace Fussballturnierverwaltung.Testdaten;

/// <summary>Eine eigene Datenbank je Testlauf (Assembly-Fixture). Angelegt wird sie von der App selbst beim ersten
/// Start, samt Migrationen und Seed (#370, rund 9 s); hier werden nur der Name vergeben und am Ende wird die
/// Datenbank wieder gelöscht. Die echte Datenbank des Nutzers wird nie berührt. Nicht <c>sealed</c>: Die GUI-Tests
/// leiten eine dünne Klasse ab (parameterloser Konstruktor für die xunit-Assembly-Fixture, #796).</summary>
public class TestDatenbank : IAsyncDisposable
{
    private readonly string _grundverbindung;

    /// <param name="praefix">Namensanfang der Datenbank, z. B. <c>turnierverwaltung_guitest_</c>.</param>
    /// <param name="grundverbindung">Verbindung zum Server ohne Datenbank; der Name wird dazugesetzt.</param>
    public TestDatenbank(string praefix, string grundverbindung)
    {
        _grundverbindung = grundverbindung;
        Name = $"{praefix}{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..6]}";
    }

    public string Name { get; }

    public string Verbindung => Verbindungstext(Name);

    /// <summary>Liest einen Einzelwert direkt aus der Test-Datenbank – für Zustände, die die Oberfläche nicht zeigt
    /// (#538). Werte nur über Parameter, nie in den SQL-Text.</summary>
    public async Task<T> WertLesenAsync<T>(string sql, params (string Name, object Wert)[] parameter)
    {
        await using var verbindung = new NpgsqlConnection(Verbindung);
        await verbindung.OpenAsync();
        await using var befehl = Befehl(verbindung, sql, parameter);
        return (T)Convert.ChangeType((await befehl.ExecuteScalarAsync())!, typeof(T));
    }

    /// <summary>Liest die erste Spalte aller Zeilen als Text (#560).</summary>
    public async Task<IReadOnlyList<string>> SpalteLesenAsync(string sql, params (string Name, object Wert)[] parameter)
    {
        await using var verbindung = new NpgsqlConnection(Verbindung);
        await verbindung.OpenAsync();
        await using var befehl = Befehl(verbindung, sql, parameter);
        await using var leser = await befehl.ExecuteReaderAsync();
        var werte = new List<string>();
        while (await leser.ReadAsync())
            werte.Add(leser.GetString(0));
        return werte;
    }

    /// <summary>Ändert die Test-Datenbank an der Oberfläche vorbei, etwa um einen fehlenden Seed-Eintrag
    /// herzustellen (#538).</summary>
    public async Task<int> AusfuehrenAsync(string sql, params (string Name, object Wert)[] parameter)
    {
        await using var verbindung = new NpgsqlConnection(Verbindung);
        await verbindung.OpenAsync();
        await using var befehl = Befehl(verbindung, sql, parameter);
        return await befehl.ExecuteNonQueryAsync();
    }

    public async ValueTask DisposeAsync()
    {
        // Die eigenen Pool-Verbindungen dieses Testprozesses freigeben; noch offene Verbindungen der App trennt FORCE.
        NpgsqlConnection.ClearAllPools();
        await using var verbindung = new NpgsqlConnection(Verbindungstext("postgres"));
        await verbindung.OpenAsync();
        await using var befehl = verbindung.CreateCommand();
        // Name wird oben selbst erzeugt (nur Kleinbuchstaben, Ziffern, Unterstriche) – keine Fremdeingabe im SQL
#pragma warning disable S2077 // Ein Bezeichner lässt sich nicht als Parameter übergeben; Name stammt aus dem Konstruktor
        befehl.CommandText = $"DROP DATABASE IF EXISTS \"{Name}\" WITH (FORCE)";
#pragma warning restore S2077
        await befehl.ExecuteNonQueryAsync();
    }

    private static NpgsqlCommand Befehl(NpgsqlConnection verbindung, string sql, (string Name, object Wert)[] parameter)
    {
        var befehl = verbindung.CreateCommand();
        befehl.CommandText = sql;
        foreach (var (name, wert) in parameter)
            befehl.Parameters.AddWithValue(name, wert);
        return befehl;
    }

    private string Verbindungstext(string datenbank) =>
        new NpgsqlConnectionStringBuilder(_grundverbindung) { Database = datenbank }.ConnectionString;
}
