using FluentAssertions;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Fussballturnierverwaltung.Tests.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Fussballturnierverwaltung.Tests.Zugaenge;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>Sperre für Migration und Seed gegen ein echtes PostgreSQL (#795, K1 = K7 aus #611). Jeder Test legt seine
/// eigene Datenbank an (die Fixture liefert nur die Grundverbindung) und löscht sie wieder.</summary>
public sealed class WartungsSperrePostgresTests(PostgresDatenbank postgres) : IClassFixture<PostgresDatenbank>
{
    private static readonly TimeSpan _frist = TimeSpan.FromSeconds(30);

    // ── K1: zwei Prozesse starten gleichzeitig ────────────

    [Fact]
    public async Task ZweiStartsGleichzeitig_GegenEineFehlendeDatenbank_LaufenVollstaendigUndOhneDubletten()
    {
        postgres.VerfuegbarOderUeberspringen();
        var name = Testdatenbanken.NeuerName(Testdatenbanken.UNITTEST, DateTime.UtcNow);
        try
        {
            await ZweiStartsAsync(name);

            await DatenbankVollstaendigUndOhneDublettenAsync(name);
        }
        finally { await AufraeumenAsync(name); }
    }

    [Fact]
    public async Task ZweiStartsGleichzeitig_GegenEineMigrierteDatenbankOhneSeed_SeedenNurEinmal()
    {
        postgres.VerfuegbarOderUeberspringen();
        var name = Testdatenbanken.NeuerName(Testdatenbanken.UNITTEST, DateTime.UtcNow);
        try
        {
            await using (var context = NeuerContext(name)) await context.Database.MigrateAsync();

            await ZweiStartsAsync(name);

            await DatenbankVollstaendigUndOhneDublettenAsync(name);
        }
        finally { await AufraeumenAsync(name); }
    }

    // ── K1: Freigabe ──────────────────────────────────────

    [Fact]
    public async Task Sperre_WartetAufDenHalter_UndGehtNachDessenFreigabeWeiter()
    {
        postgres.VerfuegbarOderUeberspringen();
        var verbindung = Verbindung("tv_sperre_warten");
        var halter = await WartungsSperre.HaltenAsync(verbindung, NullLogger.Instance);

        var zweiter = WartungsSperre.HaltenAsync(verbindung, NullLogger.Instance);
        await Task.Delay(TimeSpan.FromSeconds(1));
        zweiter.IsCompleted.Should().BeFalse("der erste Halter gibt die Sperre noch nicht frei");

        await halter.DisposeAsync();
        await using var sperre = await zweiter.WaitAsync(_frist);
    }

    [Fact]
    public async Task Sperre_GibtNachAusnahmeImGeschuetztenBlockFrei()
    {
        postgres.VerfuegbarOderUeberspringen();
        var verbindung = Verbindung("tv_sperre_ausnahme");

        var lauf = async () =>
        {
            await using var sperre = await WartungsSperre.HaltenAsync(verbindung, NullLogger.Instance);
            throw new InvalidOperationException("Migration gescheitert");
        };
        await lauf.Should().ThrowAsync<InvalidOperationException>();

        await using var danach = await WartungsSperre.HaltenAsync(
            verbindung, NullLogger.Instance, hoechstensWarten: TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Sperre_GehtAnEinenAnderenUeber_WennDerHalterHartBeendetWird()
    {
        postgres.VerfuegbarOderUeberspringen();
        var verbindung = Verbindung("tv_sperre_abbruch");
        await using var halter = await WartungsSperre.HaltenAsync(verbindung, NullLogger.Instance);

        // Wie ein abgestürzter Prozess: PostgreSQL verliert die Sitzung des Halters, ohne dass er etwas freigibt.
        await using (var verwaltung = new NpgsqlConnection(
            new NpgsqlConnectionStringBuilder(postgres.Grundverbindung) { Database = "postgres", Pooling = false }.ConnectionString))
        {
            await verwaltung.OpenAsync();
            await using var beenden = new NpgsqlCommand(
                "SELECT pg_terminate_backend(pid) FROM pg_locks WHERE locktype = 'advisory' AND classid = @bereich AND objid = hashtext(@datenbank) AND granted",
                verwaltung);
            // Nur die Sperre dieses Tests: andere Testläufe halten gleichzeitig eigene.
            beenden.Parameters.AddWithValue("datenbank", "tv_sperre_abbruch");
            beenden.Parameters.AddWithValue("bereich", 0x54564D57);
            await beenden.ExecuteScalarAsync();
        }

        await using var danach = await WartungsSperre.HaltenAsync(
            verbindung, NullLogger.Instance, hoechstensWarten: TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Sperre_MeldetNachDerHoechstdauerStattEwigZuWarten()
    {
        postgres.VerfuegbarOderUeberspringen();
        var verbindung = Verbindung("tv_sperre_zeitlimit");
        await using var halter = await WartungsSperre.HaltenAsync(verbindung, NullLogger.Instance);

        var warten = () => WartungsSperre.HaltenAsync(
            verbindung, NullLogger.Instance, hoechstensWarten: TimeSpan.FromMilliseconds(500));

        await warten.Should().ThrowAsync<WartungsSperreBelegtException>().WithMessage("*tv_sperre_zeitlimit*");
        Verbindungspruefung.VerbindungsfehlerFinden(new WartungsSperreBelegtException("x")).Should().BeNull(
            "das ist kein Verbindungsfehler, das Verbindungsformular hülfe nicht");
    }

    [Fact]
    public async Task Sperren_AufVerschiedenenDatenbanken_BlockierenSichNicht()
    {
        postgres.VerfuegbarOderUeberspringen();
        await using var eine = await WartungsSperre.HaltenAsync(Verbindung("tv_sperre_a"), NullLogger.Instance);

        await using var andere = await WartungsSperre.HaltenAsync(
            Verbindung("tv_sperre_b"), NullLogger.Instance, hoechstensWarten: TimeSpan.FromSeconds(5));
    }

    // ── Hilfen ────────────────────────────────────────────

    private string Verbindung(string datenbank) =>
        new NpgsqlConnectionStringBuilder(postgres.Grundverbindung) { Database = datenbank }.ConnectionString;

    private TurnierverwaltungDbContext NeuerContext(string datenbank) =>
        new(new DbContextOptionsBuilder<TurnierverwaltungDbContext>().UseNpgsql(Verbindung(datenbank)).Options);

    /// <summary>Zwei getrennte Kontexte, wie zwei Prozesse: erst nach dem gemeinsamen Startsignal beginnen beide.</summary>
    private async Task ZweiStartsAsync(string datenbank)
    {
        var start = new TaskCompletionSource();
        async Task Lauf()
        {
            await using var context = NeuerContext(datenbank);
            var wartung = new DatenbankWartungService(
                context, SeedTestDienst.Erzeugen(context), new ZugangsUmgebung().Protokoll(context), NullLogger<DatenbankWartungService>.Instance);
            await start.Task;
            await wartung.PruefenUndErgaenzenAsync();
        }

        var laeufe = Task.WhenAll(Task.Run(Lauf), Task.Run(Lauf));
        start.SetResult();
        await laeufe.WaitAsync(TimeSpan.FromMinutes(3));
    }

    private async Task DatenbankVollstaendigUndOhneDublettenAsync(string datenbank)
    {
        await using var context = NeuerContext(datenbank);
        (await context.Database.GetPendingMigrationsAsync()).Should().BeEmpty();

        (await context.Verbaende.CountAsync()).Should().BeGreaterThan(0);
        (await context.Laender.CountAsync()).Should().BeGreaterThan(0);
        (await context.Regelwerke.CountAsync()).Should().BeGreaterThan(0);
        (await context.TurnierInstanzen.CountAsync()).Should().BeGreaterThan(0, "die Vorlagen gehören zum Seed");

        (await context.Verbaende.GroupBy(v => v.Kurzname).CountAsync(g => g.Count() > 1)).Should().Be(0);
        (await context.Laender.GroupBy(l => l.FifaCode).CountAsync(g => g.Count() > 1)).Should().Be(0);
        (await context.Regelwerke.GroupBy(r => r.Name).CountAsync(g => g.Count() > 1)).Should().Be(0);

        // Dubletten, die nur der Seed kennt, zeigt der Vergleich mit einem einzelnen Start gegen eine frische Datenbank.
        var referenz = Testdatenbanken.NeuerName(Testdatenbanken.UNITTEST, DateTime.UtcNow);
        try
        {
            await using (var einzeln = NeuerContext(referenz))
            {
                await new DatenbankWartungService(einzeln, SeedTestDienst.Erzeugen(einzeln), new ZugangsUmgebung().Protokoll(einzeln),
                    NullLogger<DatenbankWartungService>.Instance).PruefenUndErgaenzenAsync();
            }
            (await ZaehlenAsync(datenbank)).Should().Equal(await ZaehlenAsync(referenz));
        }
        finally { await AufraeumenAsync(referenz); }
    }

    private async Task<int[]> ZaehlenAsync(string datenbank)
    {
        await using var context = NeuerContext(datenbank);
        return
        [
            await context.Verbaende.CountAsync(), await context.Laender.CountAsync(),
            await context.Mannschaften.CountAsync(), await context.Regelwerke.CountAsync(),
            await context.TurnierInstanzen.CountAsync(), await context.Ranglisten.CountAsync()
        ];
    }

    private async Task AufraeumenAsync(string datenbank)
    {
        NpgsqlConnection.ClearAllPools();
        await Testdatenbanken.LoeschenAsync(postgres.Grundverbindung, datenbank);
    }
}
