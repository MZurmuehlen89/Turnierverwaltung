using System.Diagnostics;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Infrastructure.Datenbankserver;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Fussballturnierverwaltung.Tests.Datenbankserver;

/// <summary>Ein eigener Datenbankserver in einem Ordner unter Temp (#52), mit echten PostgreSQL-Programmen. Der Pfad
/// enthält absichtlich Leerzeichen und Umlaute. Beim Aufräumen endet der Server.</summary>
public sealed class Serverumgebung : IAsyncDisposable
{
    /// <summary>Wie die Konfiguration <c>Datenbankserver:Programmordner</c> der App. Gesetzt (CI): Die Tests müssen
    /// laufen. Sonst dient die lokale PostgreSQL-Installation; ohne eine werden sie übersprungen.</summary>
    public const string VARIABLE = "Datenbankserver__Programmordner";

    private static readonly string? _vorgabe = Environment.GetEnvironmentVariable(VARIABLE);

    private readonly List<DatenbankEinrichtung> _instanzen = [];

    public string Wurzel { get; } = Path.Combine(Path.GetTempPath(), $"tv eigener Server ü {Guid.NewGuid():N}");
    public string Ordner => Path.Combine(Wurzel, "datenbankserver");
    public string Daten => Path.Combine(Ordner, "daten");
    public string Einstellungsdatei => Path.Combine(Wurzel, "einstellungen.json");

    public static string? Programmordner { get; } = string.IsNullOrWhiteSpace(_vorgabe)
        ? Path.GetDirectoryName(PostgresWerkzeuge.Standard().Finden("pg_ctl"))
        : _vorgabe;

    public static void VerfuegbarOderUeberspringen()
    {
        // Das Kennwort liegt per DPAPI in zugang.json, und die App läuft nur unter Windows.
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Den eigenen Datenbankserver gibt es nur unter Windows.");
        Assert.SkipWhen(Mutationslauf.Aktiv, "initdb ist für den Mutationslauf zu langsam.");
        Assert.SkipUnless(Programmordner is not null || !string.IsNullOrWhiteSpace(_vorgabe),
            "Keine PostgreSQL-Programme gefunden.");
    }

    /// <summary>Wie die App sie liest – ohne Zwischenspeicher eines früheren Programmlaufs.</summary>
    public Verbindungseinstellung Einstellung() =>
        new(new EinstellungenService(Einstellungsdatei), new ConfigurationBuilder().Build());

    /// <summary>Eine Instanz der App. Sie zu verwerfen (<c>Dispose</c>) entspricht einem harten Programmende: Die
    /// Sperre wird frei, der Server läuft weiter.</summary>
    public DatenbankEinrichtung Instanz(
        Func<CancellationToken, Task>? grunddaten = null, Verbindungseinstellung? einstellung = null)
    {
        var instanz = new DatenbankEinrichtung(
            einstellung ?? Einstellung(),
            new DatenbankserverProgramme(
                new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        [DatenbankserverProgramme.SCHLUESSEL] = Programmordner
                    })
                    .Build(),
                Wurzel),
            grunddaten ?? (_ => Task.CompletedTask),
            Ordner,
            NullLogger<DatenbankEinrichtung>.Instance);
        _instanzen.Add(instanz);
        return instanz;
    }

    /// <summary>Die gespeicherte Verbindung, ohne Pool: Nichts hält den Server nach dem Test fest.</summary>
    public string Verbindung() => new NpgsqlConnectionStringBuilder(Einstellung().Verbindungszeichenfolge())
    {
        Pooling = false
    }.ConnectionString;

    public async Task<bool> ErreichbarAsync() => await Verbindungspruefung.PruefenAsync(Verbindung()) is null;

    public async Task<object?> AbfragenAsync(string sql)
    {
        await using var verbindung = new NpgsqlConnection(Verbindung());
        await verbindung.OpenAsync();
        await using var befehl = new NpgsqlCommand(sql, verbindung);
        return await befehl.ExecuteScalarAsync();
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var instanz in _instanzen)
            await instanz.BeendenAsync();
        _instanzen.Clear();
        NotfallsBeenden();
        if (Directory.Exists(Wurzel))
            Directory.Delete(Wurzel, recursive: true);
    }

    // Nach einem roten Test oder einem nachgestellten Absturz läuft der Server womöglich noch.
    private void NotfallsBeenden()
    {
        if (!File.Exists(Path.Combine(Daten, "postmaster.pid")))
            return;
        var start = new ProcessStartInfo(new PostgresWerkzeuge([Programmordner!]).Finden("pg_ctl")!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in (string[])["stop", "-m", "immediate", "-w", "-D", Daten])
            start.ArgumentList.Add(argument);
        using var prozess = Process.Start(start)!;
        prozess.WaitForExit();
    }
}
