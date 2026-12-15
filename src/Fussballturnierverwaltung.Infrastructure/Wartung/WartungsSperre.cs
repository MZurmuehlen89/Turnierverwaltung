using System.Runtime.ExceptionServices;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Fussballturnierverwaltung.Infrastructure.Wartung;

/// <summary>Sperre für Migration und Seed (#795, K7 aus #611): Starten WinUI-App und Web-Server (oder zwei Server)
/// gleichzeitig, läuft das Anlegen der Datenbank, das Einspielen der Migrationen und der Seed nur in einem Prozess; die
/// übrigen warten und finden danach alles fertig vor. Die Sperre von EF Core reicht dafür nicht: Sie deckt weder
/// <c>CREATE DATABASE</c> noch den Seed ab (prüfen, dann einfügen).
///
/// Technik: eine PostgreSQL-Sitzungssperre (Advisory Lock) je Zieldatenbank, gehalten auf einer eigenen Verbindung zur
/// Verwaltungsdatenbank <c>postgres</c> – die Zieldatenbank gibt es beim ersten Start noch nicht. Ohne Pooling, sonst
/// bliebe die Sperre auf der zurückgegebenen Verbindung bestehen. Endet der Prozess oder die Verbindung, gibt
/// PostgreSQL die Sperre selbst frei.</summary>
public sealed class WartungsSperre : IAsyncDisposable
{
    /// <summary>Erster Schlüssel der Sperre („TVMW“); der zweite ist der Hash des Datenbanknamens.</summary>
    private const int SCHLUESSEL_BEREICH = 0x54564D57;
    private const string VERWALTUNGSDATENBANK = "postgres";
    private static readonly TimeSpan _pruefabstand = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan _meldeNachWarten = TimeSpan.FromSeconds(1);

    /// <summary>Wie lange ein Prozess höchstens auf einen anderen wartet.</summary>
    public static readonly TimeSpan HoechstensWarten = TimeSpan.FromMinutes(10);

    private readonly NpgsqlConnection _verbindung;

    private WartungsSperre(NpgsqlConnection verbindung) => _verbindung = verbindung;

    /// <summary>Wartet, bis die Sperre für die Datenbank der <paramref name="zeichenfolge"/> frei ist, und hält sie bis
    /// zum <see cref="DisposeAsync"/>.</summary>
    /// <exception cref="WartungsSperreBelegtException">Die Sperre blieb länger als <paramref name="hoechstensWarten"/> belegt.</exception>
    public static async Task<WartungsSperre> HaltenAsync(
        string zeichenfolge, ILogger logger, CancellationToken ct = default, TimeSpan? hoechstensWarten = null)
    {
        var ziel = new NpgsqlConnectionStringBuilder(zeichenfolge);
        var verwaltung = new NpgsqlConnectionStringBuilder(zeichenfolge)
        {
            Database = VERWALTUNGSDATENBANK,
            Pooling = false
        };
        var verbindung = await OeffnenAsync(verwaltung, ziel, ct);
        try
        {
            await Abwarten(verbindung, ziel.Database ?? "", logger, hoechstensWarten ?? HoechstensWarten, ct);
            return new WartungsSperre(verbindung);
        }
        catch
        {
            await verbindung.DisposeAsync();
            throw;
        }
    }

    /// <summary>Öffnet die Verbindung zur Verwaltungsdatenbank. Darf der Benutzer dort nicht anmelden (CONNECT entzogen,
    /// pg_hba), dient die Zieldatenbank: Gibt es sie, genügt sie für die Sperre; sonst gilt der ursprüngliche Fehler.</summary>
    private static async Task<NpgsqlConnection> OeffnenAsync(
        NpgsqlConnectionStringBuilder verwaltung, NpgsqlConnectionStringBuilder ziel, CancellationToken ct)
    {
        var verbindung = new NpgsqlConnection(verwaltung.ConnectionString);
        try
        {
            await verbindung.OpenAsync(ct);
            return verbindung;
        }
        catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.InsufficientPrivilege
            or PostgresErrorCodes.InvalidAuthorizationSpecification && !string.IsNullOrEmpty(ziel.Database))
        {
            await verbindung.DisposeAsync();
            var ersatz = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(ziel.ConnectionString) { Pooling = false }.ConnectionString);
            try
            {
                await ersatz.OpenAsync(ct);
                return ersatz;
            }
            catch (NpgsqlException)
            {
                await ersatz.DisposeAsync();
                ExceptionDispatchInfo.Capture(ex).Throw();
                throw; // nicht erreichbar: Throw() kehrt nie zurück
            }
        }
        catch
        {
            await verbindung.DisposeAsync();
            throw;
        }
    }

    private static async Task Abwarten(
        NpgsqlConnection verbindung, string datenbank, ILogger logger, TimeSpan hoechstens, CancellationToken ct)
    {
        await using var befehl = new NpgsqlCommand(
            "SELECT pg_try_advisory_lock(@bereich, hashtext(@datenbank))", verbindung);
        befehl.Parameters.AddWithValue("bereich", SCHLUESSEL_BEREICH);
        befehl.Parameters.AddWithValue("datenbank", datenbank);

        var start = DateTime.UtcNow;
        var gemeldet = false;
        while (!(bool)(await befehl.ExecuteScalarAsync(ct))!)
        {
            var gewartet = DateTime.UtcNow - start;
            if (gewartet > hoechstens)
                throw new WartungsSperreBelegtException(
                    $"Die Datenbank „{datenbank}“ wird seit {gewartet.TotalMinutes:0} Minuten von einem anderen Programm " +
                    "vorbereitet (Migration/Seed). Bitte dieses beenden oder warten und neu starten.");
            if (!gemeldet && gewartet > _meldeNachWarten)
            {
                logger.LogInformation(
                    "Ein anderes Programm bereitet die Datenbank „{Datenbank}“ vor (Migration/Seed), warte darauf.", datenbank);
                gemeldet = true;
            }
            await Task.Delay(_pruefabstand, ct);
        }
    }

    public ValueTask DisposeAsync() => _verbindung.DisposeAsync();
}
