using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Tests.Spielplan;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#866: Zwei Geräte (je ein eigener Kontext) speichern gleichzeitig. Die Gleichzeitigkeit ist gestellt, nicht
/// zufällig: Eine dritte Verbindung sperrt die Tabelle gegen Schreiben (Lesen geht), beide Vorgänge laufen an, und erst
/// wenn beide an einer Sperre hängen, gibt sie frei.</summary>
public sealed class GleichzeitigesSpeichernPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const int TURNIER = 1;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ── Finale ─────────────────────────────────────

    [Fact]
    public async Task Finale_von_zwei_Geraeten_zugleich_abgeglichen_hat_genau_ein_Spiel()
    {
        var (_, finale) = await HalbfinalsEntschiedenAsync();
        await using var a = datenbank.NeuerContext();
        await using var b = datenbank.NeuerContext();

        await GleichzeitigAsync("Spiele",
            () => new SpielplanDienste(a).Finale.AbgleichenAsync(TURNIER, Ct),
            () => new SpielplanDienste(b).Finale.AbgleichenAsync(TURNIER, Ct));

        await using var neu = datenbank.NeuerContext();
        var spiele = await neu.Spiele.Where(s => s.TurnierRundeId == finale).ToListAsync(Ct);
        spiele.Should().ContainSingle();
        new[] { spiele[0].HeimMannschaftId, spiele[0].AuswaertsMannschaftId }.Should().BeEquivalentTo(new int?[] { 1, 3 });
    }

    private async Task<(int Halbfinale, int Finale)> HalbfinalsEntschiedenAsync()
    {
        await LeerenAsync();
        await using var context = datenbank.NeuerContext();
        context.Add(new TurnierInstanz { Id = TURNIER, Name = "Turnier", SaisonOderJahr = "2027" });
        await context.SaveChangesAsync(Ct);
        SpielplanTestdaten.GrundSetupAnlegen(context, out int halbfinale, out int finale);
        SpielplanTestdaten.HalbfinalSpielAnlegen(context, 1, halbfinale, 1, 2, 1);
        SpielplanTestdaten.HalbfinalSpielAnlegen(context, 2, halbfinale, 3, 4, 3);
        await context.SaveChangesAsync(Ct);
        // Die festen Ids der Testdaten rücken die Sequenzen nicht nach.
        await context.Database.ExecuteSqlRawAsync(
            """
            SELECT setval(pg_get_serial_sequence('"Spiele"', 'Id'), 1000),
                   setval(pg_get_serial_sequence('"SpielErgebnisse"', 'Id'), 1000)
            """, Ct);
        return (halbfinale, finale);
    }

    // ── Hilfen ─────────────────────────────────────

    private async Task LeerenAsync()
    {
        datenbank.VerfuegbarOderUeberspringen();
        await using var context = datenbank.NeuerContext();
        var tabellen = context.Model.GetEntityTypes().Select(t => $"\"{t.GetTableName()}\"").Distinct();
        var sql = $"TRUNCATE {string.Join(", ", tabellen)} RESTART IDENTITY CASCADE";
        await context.Database.ExecuteSqlRawAsync(sql, Ct);
    }

    /// <summary>Startet beide Vorgänge, während <paramref name="tabelle"/> gegen Schreiben gesperrt ist, und gibt erst
    /// frei, wenn beide warten.</summary>
    private async Task GleichzeitigAsync(string tabelle, Func<Task> erster, Func<Task> zweiter)
    {
        await using var schranke = new NpgsqlConnection(datenbank.Verbindung);
        await schranke.OpenAsync(Ct);
        await using var transaktion = await schranke.BeginTransactionAsync(Ct);
        await using (var sperren = new NpgsqlCommand($"LOCK TABLE \"{tabelle}\" IN SHARE MODE", schranke))
            await sperren.ExecuteNonQueryAsync(Ct);

        var vorgaenge = Task.WhenAll(Task.Run(erster, Ct), Task.Run(zweiter, Ct));
        await BeideWartenAsync(vorgaenge);
        await transaktion.CommitAsync(Ct);
        await vorgaenge;
    }

    /// <summary>Beobachtet auf eigener Verbindung ohne Transaktion: Darin bliebe <c>pg_stat_activity</c> stehen.</summary>
    private async Task BeideWartenAsync(Task vorgaenge)
    {
        await using var beobachter = new NpgsqlConnection(datenbank.Verbindung);
        await beobachter.OpenAsync(Ct);
        await using var wartende = new NpgsqlCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'", beobachter);

        var frist = DateTime.UtcNow.AddSeconds(20);
        while ((long)(await wartende.ExecuteScalarAsync(Ct))! < 2)
        {
            // Ein Vorgang ist fertig, ohne zu warten: seinen Fehler zeigen, sonst den der Frist
            if (vorgaenge.IsCompleted) await vorgaenge;
            DateTime.UtcNow.Should().BeBefore(frist, "beide Vorgänge sollen an einer Sperre warten");
            await Task.Delay(20, Ct);
        }
    }
}
