using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Fussballturnierverwaltung.Infrastructure.Wartung;

public record DatenbankStatus(
    string Version,
    int AnzahlEingespielteMigrationen,
    IReadOnlyList<string> AusstehendeMigrationen);

public record DatenbankPruefErgebnis(
    IReadOnlyList<string> EingespielteMigrationen,
    IReadOnlyList<SeedProtokollEintrag> StammdatenErgaenzungen);

/// <summary>Issue #370: Datenbank aufbauen/aktualisieren (Migrationen) und fehlende Stammdaten ergänzen — beim
/// App-Start und per Hand auf der Seite "Datenbankwartung". Nicht destruktiv: der Seed legt nur Fehlendes an.</summary>
public class DatenbankWartungService
{
    private readonly TurnierverwaltungDbContext _context;
    private readonly SeedDatenService _seed;
    private readonly AnmeldeProtokoll _protokoll;
    private readonly ILogger<DatenbankWartungService> _logger;

    public DatenbankWartungService(
        TurnierverwaltungDbContext context,
        SeedDatenService seed,
        AnmeldeProtokoll protokoll,
        ILogger<DatenbankWartungService> logger)
    {
        _context = context;
        _seed = seed;
        _protokoll = protokoll;
        _logger = logger;
    }

    /// <summary>Server-/Datenbankname aus der Verbindungszeichenfolge (ohne Verbindungsaufbau) — für
    /// Fehlermeldungen, wenn der Server gar nicht erreichbar ist.</summary>
    public (string Server, string Datenbank) Verbindungsziel()
    {
        // DataSource liefert bei Npgsql „tcp://host:port“ – für die Anzeige Host und Port getrennt lesen.
        var verbindung = new NpgsqlConnectionStringBuilder(_context.Database.GetConnectionString());
        return ($"{verbindung.Host}:{verbindung.Port}", verbindung.Database ?? "");
    }

    public async Task<DatenbankStatus> StatusAbrufenAsync(CancellationToken ct = default)
    {
        var eingespielt = await _context.Database.GetAppliedMigrationsAsync(ct);
        var ausstehend = await _context.Database.GetPendingMigrationsAsync(ct);
        return new DatenbankStatus(await VersionAsync(ct), eingespielt.Count(), [.. ausstehend]);
    }

    private async Task<string> VersionAsync(CancellationToken ct)
    {
        await _context.Database.OpenConnectionAsync(ct);
        try
        {
            return ((NpgsqlConnection)_context.Database.GetDbConnection()).PostgreSqlVersion.ToString();
        }
        finally
        {
            await _context.Database.CloseConnectionAsync();
        }
    }

    /// <summary>Legt die Datenbank bei Bedarf an, spielt fehlende Migrationen ein, ergänzt danach fehlende
    /// Stammdaten (Erst-Seed bei leerer Datenbank) und löscht abgelaufene Protokolleinträge (#846).</summary>
    public async Task<DatenbankPruefErgebnis> PruefenUndErgaenzenAsync(CancellationToken ct = default)
    {
        // Migration und Seed zusammen unter der Sperre, damit zwei Prozesse (WinUI, Web-Server) sich nicht überholen (#795).
        await using var sperre = await WartungsSperre.HaltenAsync(_context.Database.GetConnectionString()!, _logger, ct);
        List<string> ausstehend = [.. await _context.Database.GetPendingMigrationsAsync(ct)];
        if (ausstehend.Count > 0)
        {
            _logger.LogInformation("{Anzahl} Migration(en) werden eingespielt: {Migrationen}",
                ausstehend.Count, string.Join(", ", ausstehend));
            await _context.Database.MigrateAsync(ct);
        }

        var ergaenzungen = await OhneBenutzerAsync(() => _seed.InitialisierenAsync(ct));
        await _protokoll.AlteLoeschenAsync(ct);
        return new DatenbankPruefErgebnis(ausstehend, ergaenzungen);
    }

    private async Task<T> OhneBenutzerAsync<T>(Func<Task<T>> seed)
    {
        _context.OhneBenutzer = true;
        try
        {
            return await seed();
        }
        finally
        {
            _context.OhneBenutzer = false;
        }
    }
}
