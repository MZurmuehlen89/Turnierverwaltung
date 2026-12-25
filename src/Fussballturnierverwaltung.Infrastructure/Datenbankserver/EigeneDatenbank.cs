using Fussballturnierverwaltung.Infrastructure.Wartung;
using Npgsql;

namespace Fussballturnierverwaltung.Infrastructure.Datenbankserver;

/// <summary>Anmeldung und Datenbank der App auf dem eigenen Server (#52), wie in build/PostgreSQL-Einrichten.ps1.</summary>
internal static class EigeneDatenbank
{
    public const string ANMELDUNG = "turnierverwaltung";
    public const string DATENBANK = "turnierverwaltung";

    /// <summary>Legt Anmeldung (kein Superuser, darf Datenbanken anlegen) und Datenbank an, wenn sie fehlen. Eine
    /// vorhandene Anmeldung bekommt das neue Kennwort.</summary>
    /// <param name="kennwort">Nur Buchstaben und Ziffern (<see cref="ServerZugang.NeuesKennwort"/>): <c>CREATE
    /// ROLE</c> nimmt keine Parameter an.</param>
    public static async Task AnlegenAsync(string administratorVerbindung, string kennwort, CancellationToken ct)
    {
        await using var verbindung = new NpgsqlConnection(administratorVerbindung);
        await verbindung.OpenAsync(ct);

        var befehl = await GibtEsAsync(verbindung, "pg_roles WHERE rolname", ANMELDUNG, ct) ? "ALTER" : "CREATE";
        await AusfuehrenAsync(verbindung, $"{befehl} ROLE {ANMELDUNG} LOGIN CREATEDB PASSWORD '{kennwort}'", ct);

        if (!await GibtEsAsync(verbindung, "pg_database WHERE datname", DATENBANK, ct))
            await AusfuehrenAsync(verbindung,
                $"CREATE DATABASE {DATENBANK} OWNER {ANMELDUNG} {DatenbankSicherungService.ANLAGE_KLAUSEL}", ct);
    }

    private static async Task<bool> GibtEsAsync(
        NpgsqlConnection verbindung, string quelle, string name, CancellationToken ct)
    {
        await using var abfrage = new NpgsqlCommand($"SELECT 1 FROM {quelle} = @name", verbindung);
        abfrage.Parameters.AddWithValue(nameof(name), name);
        return await abfrage.ExecuteScalarAsync(ct) is not null;
    }

    private static async Task AusfuehrenAsync(NpgsqlConnection verbindung, string sql, CancellationToken ct)
    {
        await using var befehl = new NpgsqlCommand(sql, verbindung);
        await befehl.ExecuteNonQueryAsync(ct);
    }
}
