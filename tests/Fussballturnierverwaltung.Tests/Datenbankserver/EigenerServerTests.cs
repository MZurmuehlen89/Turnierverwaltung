using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Fussballturnierverwaltung.Tests.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Fussballturnierverwaltung.Tests.Zugaenge;

namespace Fussballturnierverwaltung.Tests.Datenbankserver;

/// <summary>Ein einmal eingerichteter Server für die Tests, die ihn nur benutzen (<c>initdb</c> dauert). Statt des
/// vollen Seeds spielt er nur die Migrationen ein. Zwischen den Tests ist er beendet.</summary>
public sealed class EingerichteterServer : IAsyncLifetime
{
    public Serverumgebung Umgebung { get; } = new();

    public async ValueTask InitializeAsync()
    {
        if (!OperatingSystem.IsWindows() || Mutationslauf.Aktiv || Serverumgebung.Programmordner is null)
            return;
        var instanz = Umgebung.Instanz(async ct =>
        {
            await using var context = EigenerServerTests.Kontext(Umgebung.Verbindung());
            await context.Database.MigrateAsync(ct);
        });
        await instanz.EinrichtenAsync();
        await instanz.BeendenAsync();
    }

    public ValueTask DisposeAsync() => Umgebung.DisposeAsync();
}

/// <summary>Der eigene Datenbankserver (#52, K2, K5) gegen echte PostgreSQL-Programme.</summary>
public sealed class EigenerServerTests(EingerichteterServer server) : IClassFixture<EingerichteterServer>
{
    private Serverumgebung Umgebung => server.Umgebung;

    public static TurnierverwaltungDbContext Kontext(string verbindung) =>
        new(new DbContextOptionsBuilder<TurnierverwaltungDbContext>().UseNpgsql(verbindung).Options);

    // ── K2: wiederholbar ───────────────────────────

    [Fact]
    public async Task Einrichten_NachAbbruchInJedemSchritt_WirdFertigOhneEtwasDoppeltOderNeu()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        await using var umgebung = new Serverumgebung();
        var zugang = Path.Combine(umgebung.Ordner, "zugang.json");
        var kennwortdatei = Path.Combine(umgebung.Ordner, "kennwort.tmp");

        await AbbrechenBeiAsync(umgebung, EinrichtungsSchritt.Datenbankordner);
        // Hart beendet mitten in initdb: Der halbe Ordner und die Kennwortdatei liegen noch da
        var halb = Directory.CreateDirectory(Path.Combine(umgebung.Ordner, "initdb-abgebrochen")).FullName;
        await File.WriteAllTextAsync(Path.Combine(halb, "halb"), "");
        await File.WriteAllTextAsync(kennwortdatei, "altes Kennwort");

        await AbbrechenBeiAsync(umgebung, EinrichtungsSchritt.ServerStart);
        Directory.Exists(umgebung.Daten).Should().BeTrue();
        Directory.Exists(halb).Should().BeFalse();
        File.Exists(kennwortdatei).Should().BeFalse("das Kennwort steht nach initdb nirgends im Klartext");
        var marke = Path.Combine(umgebung.Daten, "marke.txt");
        await File.WriteAllTextAsync(marke, "derselbe Datenordner");
        var administrator = await AdministratorKennwortAsync(zugang);

        await AbbrechenBeiAsync(umgebung, EinrichtungsSchritt.Datenbank);
        await AbbrechenBeiAsync(umgebung, EinrichtungsSchritt.Grunddaten);
        var kennwort = umgebung.Einstellung().Anzeigen().KennwortVerschluesselt;

        List<EinrichtungsSchritt> gemeldet = [];
        await umgebung.Instanz(async ct =>
        {
            await using var context = Kontext(umgebung.Verbindung());
            await new DatenbankWartungService(context, SeedTestDienst.Erzeugen(context), new ZugangsUmgebung().Protokoll(context),
                NullLogger<DatenbankWartungService>.Instance).PruefenUndErgaenzenAsync(ct);
        }).EinrichtenAsync(new Fortschritt(gemeldet.Add));

        gemeldet.Should().Equal(EinrichtungsSchritt.Datenbankordner, EinrichtungsSchritt.ServerStart,
            EinrichtungsSchritt.Datenbank, EinrichtungsSchritt.Grunddaten);
        File.Exists(marke).Should().BeTrue("ein vorhandener Datenordner wird nicht angefasst");
        Directory.EnumerateDirectories(umgebung.Ordner).Should().Equal(umgebung.Daten);
        (await AdministratorKennwortAsync(zugang) == administrator).Should().BeTrue("das Kennwort wird wiederverwendet");

        var verbindung = umgebung.Einstellung().Anzeigen();
        verbindung.EigenerServer.Should().BeTrue();
        verbindung.Server.Should().Be("localhost");
        verbindung.Benutzer.Should().Be("turnierverwaltung");
        (verbindung.KennwortVerschluesselt == kennwort).Should().BeTrue("eine stehende Verbindung bleibt, wie sie ist");

        (await umgebung.AbfragenAsync("SELECT count(*) FROM pg_database WHERE datname = 'turnierverwaltung'"))
            .Should().Be(1L);
        (await umgebung.AbfragenAsync("SELECT rolsuper FROM pg_roles WHERE rolname = current_user")).Should().Be(false);
        (await umgebung.AbfragenAsync("SELECT count(*) FROM \"Verbaende\"")).Should().NotBe(0L);
    }

    [Fact]
    public async Task Einrichten_OhneEinstellungsdatei_StelltDenZugangMitAllenDatenWiederHer()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        var erste = Umgebung.Instanz();
        await erste.StartenAsync();
        await Umgebung.AbfragenAsync("CREATE TABLE IF NOT EXISTS merker (text text); INSERT INTO merker VALUES ('bleibt')");
        await erste.BeendenAsync();
        File.Delete(Umgebung.Einstellungsdatei);

        var zweite = Umgebung.Instanz();
        await zweite.EinrichtenAsync();

        Umgebung.Einstellung().Anzeigen().EigenerServer.Should().BeTrue();
        (await Umgebung.AbfragenAsync("SELECT text FROM merker LIMIT 1")).Should().Be("bleibt");
        await zweite.BeendenAsync();
    }

    [Fact]
    public async Task Starten_GespeicherterPortBelegt_NimmtEinenAnderenUndFuehrtDieVerbindungNach()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        var einstellung = Umgebung.Einstellung();
        var bisher = einstellung.Anzeigen().Port;
        // Wie in der App: Die Zeichenfolge ist schon zwischengespeichert, bevor der Server startet
        _ = einstellung.Verbindungszeichenfolge();
        using var fremd = new TcpListener(IPAddress.Loopback, bisher);
        fremd.Start();

        var instanz = Umgebung.Instanz(einstellung: einstellung);
        await instanz.StartenAsync();

        einstellung.Anzeigen().Port.Should().NotBe(bisher);
        // Nur den Port vergleichen: Die Zeichenfolge enthält das Kennwort und gehört in keine Testmeldung
        new NpgsqlConnectionStringBuilder(einstellung.Verbindungszeichenfolge()).Port
            .Should().Be(einstellung.Anzeigen().Port);
        (await Umgebung.ErreichbarAsync()).Should().BeTrue();
        await instanz.BeendenAsync();
    }

    [Fact]
    public async Task Beenden_ZweiteInstanz_ServerLaeuftBisZurLetzten()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        var erste = Umgebung.Instanz();
        var zweite = Umgebung.Instanz();
        await erste.StartenAsync();
        await zweite.StartenAsync();

        await erste.BeendenAsync();
        (await Umgebung.ErreichbarAsync()).Should().BeTrue("die zweite Instanz nutzt ihn noch");

        await zweite.BeendenAsync();
        (await Umgebung.ErreichbarAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Starten_NachAbsturz_UebernimmtDenLaufendenServerUndBeendetIhn()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        var abgestuerzt = Umgebung.Instanz();
        await abgestuerzt.StartenAsync();
        var port = Umgebung.Einstellung().Anzeigen().Port;
        abgestuerzt.Dispose();

        var naechste = Umgebung.Instanz();
        await naechste.StartenAsync();

        Umgebung.Einstellung().Anzeigen().Port.Should().Be(port);
        await naechste.BeendenAsync();
        (await Umgebung.ErreichbarAsync()).Should().BeFalse();
    }

    // ── K5: Sicherung mit den Programmen des eigenen Servers ──

    [Fact]
    public async Task SichernUndWiederherstellen_NurMitDenProgrammenDesEigenenServers()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        var instanz = Umgebung.Instanz();
        await instanz.StartenAsync();
        var werkzeuge = new PostgresWerkzeuge([Serverumgebung.Programmordner!]);
        var verbindung = Umgebung.Einstellung().Verbindungszeichenfolge();

        Sicherung sicherung;
        await using (var context = Kontext(verbindung))
            sicherung = await Dienst(context, werkzeuge).SichernAsync(Path.Combine(Umgebung.Wurzel, "sicherungen"));
        await Umgebung.AbfragenAsync("CREATE TABLE danach (zahl int)");

        await using (var context = Kontext(verbindung))
            await Dienst(context, werkzeuge).WiederherstellenAsync(sicherung.Pfad);

        (await Umgebung.AbfragenAsync("SELECT to_regclass('public.danach') IS NULL")).Should().Be(true);
        await instanz.BeendenAsync();
    }

    // ── Fehlerfälle ────────────────────────────────

    [Fact]
    public async Task Einrichten_VorhandenerDatenordnerOhneZugang_BleibtUnveraendert()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        await using var umgebung = new Serverumgebung();
        var fremd = Path.Combine(Directory.CreateDirectory(umgebung.Daten).FullName, "wichtig.txt");
        await File.WriteAllTextAsync(fremd, "unersetzlich");

        var einrichten = () => umgebung.Instanz().EinrichtenAsync();

        (await einrichten.Should().ThrowAsync<DatenbankEinrichtungException>()).Which.Message
            .Should().Contain("zugang.json");
        (await File.ReadAllTextAsync(fremd)).Should().Be("unersetzlich");
        File.Exists(Path.Combine(umgebung.Ordner, "zugang.json")).Should().BeFalse();
    }

    [Fact]
    public async Task Starten_FehlerhafteEinstellungDesServers_MeldetDieUrsacheAusDemProtokoll()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        var datei = Path.Combine(Umgebung.Daten, "postgresql.conf");
        var bisher = await File.ReadAllTextAsync(datei);
        await File.AppendAllTextAsync(datei, "\ngibt_es_nicht = 1\n");
        try
        {
            var instanz = Umgebung.Instanz();
            var starten = () => instanz.StartenAsync();

            (await starten.Should().ThrowAsync<DatenbankEinrichtungException>()).Which.Message
                .Should().StartWith("Der Datenbankserver ist nicht gestartet.").And.Contain("gibt_es_nicht");
            await instanz.BeendenAsync();
        }
        finally
        {
            await File.WriteAllTextAsync(datei, bisher);
        }
    }

    [Fact]
    public async Task Starten_LeererDatenordner_NenntIhnInDerMeldung()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        await using var umgebung = new Serverumgebung();
        Directory.CreateDirectory(umgebung.Daten);

        var starten = () => umgebung.Instanz().StartenAsync();

        (await starten.Should().ThrowAsync<DatenbankEinrichtungException>()).Which.Message
            .Should().Contain(umgebung.Daten);
    }

    [Fact]
    public async Task Starten_OhneDatenordner_LegtKeinenAn()
    {
        Serverumgebung.VerfuegbarOderUeberspringen();
        await using var umgebung = new Serverumgebung();

        var starten = () => umgebung.Instanz().StartenAsync();

        await starten.Should().ThrowAsync<DatenbankEinrichtungException>();
        Directory.Exists(umgebung.Ordner).Should().BeFalse();
    }

    // ── Hilfen ─────────────────────────────────────

    private static async Task<string?> AdministratorKennwortAsync(string zugang)
    {
        using var inhalt = JsonDocument.Parse(await File.ReadAllTextAsync(zugang));
        return inhalt.RootElement.GetProperty("KennwortVerschluesselt").GetString();
    }

    private static DatenbankSicherungService Dienst(TurnierverwaltungDbContext context, PostgresWerkzeuge werkzeuge) =>
        new(context, werkzeuge, NullLogger<DatenbankSicherungService>.Instance);

    /// <summary>Bricht ab, bevor der Schritt beginnt, und endet wie ein hart beendetes Programm.</summary>
    private static async Task AbbrechenBeiAsync(Serverumgebung umgebung, EinrichtungsSchritt schritt)
    {
        using var instanz = umgebung.Instanz();
        var einrichten = () => instanz.EinrichtenAsync(new Fortschritt(beginnt =>
        {
            if (beginnt == schritt) throw new OperationCanceledException();
        }));
        await einrichten.Should().ThrowAsync<OperationCanceledException>();
    }

    private sealed class Fortschritt(Action<EinrichtungsSchritt> melden) : IProgress<EinrichtungsSchritt>
    {
        public void Report(EinrichtungsSchritt value) => melden(value);
    }
}
