using System.Collections.Concurrent;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Eine frische PostgreSQL-Datenbank für Tests, die das echte Verhalten brauchen (#49): Sortierung, Umlaute,
/// Fehler beim Verbindungsaufbau. Die Grundverbindung kommt aus <see cref="VARIABLE"/> (CI: Dienst-Container) – ist sie
/// gesetzt, muss sie funktionieren. Ohne die Variable wird das lokale PostgreSQL mit der Anmeldung aus
/// build/PostgreSQL-Einrichten.ps1 versucht; fehlt es, werden die Tests übersprungen statt rot.</summary>
public sealed class PostgresDatenbank : IAsyncLifetime
{
    public const string VARIABLE = "TURNIERVERWALTUNG_TEST_POSTGRES";
    private const string LOKAL = "Host=localhost;Port=5432;Username=turnierverwaltung";

    private readonly string? _vorgabe = Environment.GetEnvironmentVariable(VARIABLE);

    public string Name { get; } = Testdatenbanken.NeuerName(Testdatenbanken.UNITTEST, DateTime.UtcNow);
    public bool Verfuegbar { get; private set; }
    public string Grundverbindung => string.IsNullOrWhiteSpace(_vorgabe) ? LOKAL : _vorgabe;
    public string Verbindung => new NpgsqlConnectionStringBuilder(Grundverbindung) { Database = Name }.ConnectionString;

    public TurnierverwaltungDbContext NeuerContext() =>
        new(new DbContextOptionsBuilder<TurnierverwaltungDbContext>().UseNpgsql(Verbindung).Options);

    /// <summary>Je Grundverbindung einmal im Prozess: Reste abgebrochener Läufe entfernen (#787).</summary>
    private static readonly ConcurrentDictionary<string, Lazy<Task>> _aufraeumen = new();

    public async ValueTask InitializeAsync()
    {
        try
        {
            await using var context = NeuerContext();
            await context.Database.MigrateAsync();
            Verfuegbar = true;
        }
        catch (NpgsqlException) when (string.IsNullOrWhiteSpace(_vorgabe))
        {
            // Kein lokales PostgreSQL – die Tests melden sich als übersprungen.
            return;
        }

        // Erst wenn der Server erreichbar ist und außerhalb des catch: Ein Fehler beim Aufräumen soll rot werden,
        // nicht alle Tests still überspringen.
        await _aufraeumen.GetOrAdd(Grundverbindung,
            g => new Lazy<Task>(() => Testdatenbanken.AlteResteLoeschenAsync(g, DateTime.UtcNow))).Value;
    }

    /// <summary>Löscht auch nach gescheiterter Initialisierung: <c>MigrateAsync</c> kann die Datenbank schon angelegt
    /// haben, bevor es scheitert (#787). Ist dann gar kein Server erreichbar, bleibt der Fehler still.</summary>
    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        try
        {
            await Testdatenbanken.LoeschenAsync(Grundverbindung, Name);
        }
        catch (NpgsqlException) when (!Verfuegbar)
        {
            // Kein PostgreSQL – es gibt nichts zu löschen.
        }
    }

    public void VerfuegbarOderUeberspringen() =>
        Assert.SkipUnless(Verfuegbar, $"Kein PostgreSQL erreichbar ({VARIABLE} nicht gesetzt, lokal keins eingerichtet).");
}
