using System.Data;
using System.Data.Common;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Microsoft.EntityFrameworkCore;

namespace Fussballturnierverwaltung.Infrastructure.Persistenz;

/// <summary>Turniersperre für kurze Abläufe, die erst lesen und danach schreiben (#866): eine PostgreSQL-Sitzungssperre
/// (Advisory Lock) je Turnier auf der Verbindung des Kontexts. Keine Transaktionssperre, weil manche Abläufe innen selbst
/// eine Transaktion öffnen. Ohne relationale Datenbank (InMemory) tut sie nichts.</summary>
public sealed class Ablaufsperre(TurnierverwaltungDbContext context) : IAblaufsperre
{
    public Task<IAsyncDisposable> HaltenAsync(int turnierInstanzId, CancellationToken ct = default)
        => context.TurnierSperrenAsync(turnierInstanzId, ct);
}

internal static class AblaufsperreImKontext
{
    /// <summary>Erster Schlüssel der Sperre („TVMA“), verschieden von der <c>WartungsSperre</c>.</summary>
    private const int SCHLUESSEL_BEREICH = 0x54564D41;
    private const string SPERREN = "SELECT pg_advisory_lock(@bereich, @turnier)";
    private const string FREIGEBEN = "SELECT pg_advisory_unlock(@bereich, @turnier)";

    /// <summary>Wartet höchstens so lange wie jeder Befehl (Command-Timeout).</summary>
    public static async Task<IAsyncDisposable> TurnierSperrenAsync(
        this TurnierverwaltungDbContext context, int turnierInstanzId, CancellationToken ct = default)
    {
        if (!context.Database.IsRelational()) return Gehalten.Nichts;

        await context.Database.OpenConnectionAsync(ct);
        try
        {
            await AusfuehrenAsync(context, SPERREN, turnierInstanzId, ct);
        }
        catch
        {
            await context.Database.CloseConnectionAsync();
            throw;
        }
        return new Gehalten(context, turnierInstanzId);
    }

    /// <summary>Als Befehl direkt auf der Verbindung: Die <see cref="Turniersperre"/> wiese <c>ExecuteSql</c> bei Helfern
    /// ab, und gesperrt wird hier nichts, was gespeichert würde.</summary>
    private static async Task AusfuehrenAsync(
        TurnierverwaltungDbContext context, string befehlstext, int turnierInstanzId, CancellationToken ct)
    {
        await using var befehl = context.Database.GetDbConnection().CreateCommand();
        befehl.CommandText = befehlstext;
        ParameterHinzufuegen(befehl, "bereich", SCHLUESSEL_BEREICH);
        ParameterHinzufuegen(befehl, "turnier", turnierInstanzId);
        await befehl.ExecuteNonQueryAsync(ct);
    }

    private static void ParameterHinzufuegen(DbCommand befehl, string name, int wert)
    {
        var parameter = befehl.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = wert;
        befehl.Parameters.Add(parameter);
    }

    private sealed class Gehalten(TurnierverwaltungDbContext? context, int turnierInstanzId) : IAsyncDisposable
    {
        public static readonly Gehalten Nichts = new(null, 0);

        public async ValueTask DisposeAsync()
        {
            if (context is null) return;
            try
            {
                // Auch nach Fehler und Abbruch freigeben. Ist die Verbindung gebrochen, ist die Sperre ohnehin weg.
                if (context.Database.GetDbConnection().State == ConnectionState.Open)
                    await AusfuehrenAsync(context, FREIGEBEN, turnierInstanzId, CancellationToken.None);
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }
    }
}
