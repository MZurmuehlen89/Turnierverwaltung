using System.Net.Sockets;
using Npgsql;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz;

/// <summary>Prüft eine Datenbankverbindung, bevor sie gespeichert wird oder die App damit startet (#49), und
/// übersetzt die typischen Fehler in eine verständliche Ursache. Erfolg wird nicht gemeldet, nur Fehler.</summary>
public static class Verbindungspruefung
{
    private const int WARTEZEIT_SEKUNDEN = 5;
    private const string PG_PASSWORD = "PGPASSWORD";

    /// <returns>Die Ursache als Text, oder <c>null</c>, wenn die Verbindung steht.</returns>
    public static async Task<string?> PruefenAsync(string zeichenfolge, CancellationToken ct = default)
    {
        var builder = new NpgsqlConnectionStringBuilder(zeichenfolge) { Timeout = WARTEZEIT_SEKUNDEN };
        try
        {
            await using var verbindung = await OeffnenAsync(builder.ConnectionString, ct);
            return null;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.InvalidCatalogName)
        {
            // Die Datenbank fehlt – die App legt sie beim Start an, wenn die Anmeldung selbst funktioniert.
            return await AnmeldungOhneDatenbankPruefenAsync(builder, ct);
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException)
        {
            return Ursache(ex, builder);
        }
    }

    private static async Task<string?> AnmeldungOhneDatenbankPruefenAsync(
        NpgsqlConnectionStringBuilder builder, CancellationToken ct)
    {
        var ohneDatenbank = new NpgsqlConnectionStringBuilder(builder.ConnectionString) { Database = "postgres" };
        try
        {
            await using var verbindung = await OeffnenAsync(ohneDatenbank.ConnectionString, ct);
            await using var recht = new NpgsqlCommand(
                "SELECT rolcreatedb OR rolsuper FROM pg_roles WHERE rolname = current_user", verbindung);
            return await recht.ExecuteScalarAsync(ct) is true
                ? null
                : Ursache(new PostgresException("", "FATAL", "FATAL", PostgresErrorCodes.InvalidCatalogName), builder);
        }
        catch (Exception ex) when (ex is NpgsqlException or TimeoutException)
        {
            return Ursache(ex, builder);
        }
    }

    /// <summary>Öffnet die Verbindung und versucht es nach einem Abbruch genau einmal neu (#680): PostgreSQL schließt
    /// den Socket unter Windows erst mit dem Prozessende, und zwar hart (RST). Liest der Client nicht schnell genug,
    /// geht dabei die Meldung verloren, warum die Anmeldung abgelehnt wurde. Nur hier, nicht für alle Verbindungen der
    /// App (kein <c>EnableRetryOnFailure</c>): Das würde auch Schreibvorgänge wiederholen (#740).</summary>
    private static async Task<NpgsqlConnection> OeffnenAsync(string zeichenfolge, CancellationToken ct)
    {
        try
        {
            return await EinmalOeffnenAsync(zeichenfolge, ct);
        }
        catch (NpgsqlException ex) when (IstVerbindungsabbruch(ex))
        {
            return await EinmalOeffnenAsync(zeichenfolge, ct);
        }
    }

    private static async Task<NpgsqlConnection> EinmalOeffnenAsync(string zeichenfolge, CancellationToken ct)
    {
        var verbindung = new NpgsqlConnection(zeichenfolge);
        try
        {
            await verbindung.OpenAsync(ct);
            return verbindung;
        }
        catch
        {
            await verbindung.DisposeAsync();
            throw;
        }
    }

    /// <summary>Hat die Gegenseite eine bestehende Verbindung hart abgebrochen? Npgsql verpackt die
    /// <see cref="SocketException"/> beim Lesen zusätzlich in eine <see cref="IOException"/>.</summary>
    public static bool IstVerbindungsabbruch(Exception ex)
    {
        for (var aktuell = ex; aktuell is not null; aktuell = aktuell.InnerException)
        {
            if (aktuell is SocketException { SocketErrorCode: SocketError.ConnectionReset }) return true;
        }
        return false;
    }

    /// <summary>Der Verbindungsfehler in der Kette der inneren Ausnahmen – <c>null</c>, wenn die Ausnahme etwas
    /// anderes ist (etwa eine fehlerhafte Migration), bei dem andere Zugangsdaten nicht helfen.</summary>
    public static Exception? VerbindungsfehlerFinden(Exception ex)
    {
        for (var aktuell = ex; aktuell is not null; aktuell = aktuell.InnerException)
        {
            if (aktuell is PostgresException postgres)
                return postgres.SqlState is PostgresErrorCodes.InvalidPassword
                    or PostgresErrorCodes.InvalidAuthorizationSpecification
                    or PostgresErrorCodes.InvalidCatalogName
                    or PostgresErrorCodes.InsufficientPrivilege ? postgres : null;
            if (aktuell is NpgsqlException or TimeoutException) return aktuell;
        }
        return null;
    }

    public static string Ursache(Exception ex, NpgsqlConnectionStringBuilder ziel) =>
        Ursache(ex, ziel, Environment.GetEnvironmentVariable(PG_PASSWORD));

    /// <param name="pgPassword">Wert der Umgebungsvariable PGPASSWORD. Npgsql nimmt sie ohne Kennwort in der Verbindung
    /// vor der Kennwortdatei – ein veraltetes oder fremdes Kennwort darin führt sonst ohne Erklärung zur Ablehnung
    /// (so geschehen auf dem CI-Runner, #49).</param>
    public static string Ursache(Exception ex, NpgsqlConnectionStringBuilder ziel, string? pgPassword) => ex switch
    {
        PostgresException { SqlState: PostgresErrorCodes.InvalidPassword or PostgresErrorCodes.InvalidAuthorizationSpecification }
            => $"Anmeldung als „{ziel.Username}“ abgelehnt: Kennwort falsch oder fehlt."
               + (ex is PostgresException { SqlState: PostgresErrorCodes.InvalidPassword }
                  && string.IsNullOrEmpty(ziel.Password) && !string.IsNullOrEmpty(pgPassword)
                   ? $" Die Umgebungsvariable {PG_PASSWORD} ist gesetzt und hat Vorrang vor der Kennwortdatei (pgpass.conf)."
                   : ""),
        PostgresException { SqlState: PostgresErrorCodes.InvalidCatalogName }
            => $"Die Datenbank „{ziel.Database}“ gibt es nicht, und „{ziel.Username}“ darf keine anlegen.",
        PostgresException { SqlState: PostgresErrorCodes.InsufficientPrivilege }
            => $"„{ziel.Username}“ fehlen Rechte an der Datenbank „{ziel.Database}“ (anlegen oder ändern).",
        PostgresException postgres => postgres.MessageText,
        // Vor dem nächsten Zweig: Der Dienst läuft ja. Oft verdeckt der Abbruch eine abgelehnte Anmeldung (#680).
        _ when IstVerbindungsabbruch(ex)
            => $"Die Verbindung zu {ziel.Host}:{ziel.Port} wurde abgebrochen. "
               + "Bitte Benutzername und Kennwort prüfen und es noch einmal versuchen.",
        _ when ex is TimeoutException || ex.InnerException is SocketException or TimeoutException
            => $"Keine Verbindung zu {ziel.Host}:{ziel.Port} – läuft der PostgreSQL-Dienst?",
        _ => ex.Message
    };
}
