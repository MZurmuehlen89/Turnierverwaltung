using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Erweiterungen;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Spielplan;
using Fussballturnierverwaltung.Tests.Web;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#658 K8 mit den Registrierungen der App gegen PostgreSQL: Ein Helfer sieht alles und ändert nichts.</summary>
public sealed class NurLesenPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>, IAsyncLifetime
{
    private static readonly Benutzer _helfer = Benutzer.Helfer(1, "Feld 1 – Anna");

    private readonly WarnungsSammler _warnungen = new();
    private WebUmgebung _umgebung = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        datenbank.VerfuegbarOderUeberspringen();
        _umgebung = new WebUmgebung(MitPostgres);
        await using var context = datenbank.NeuerContext();
        if (await context.TurnierInstanzen.AnyAsync(Ct)) return;
        // Ligaphase und Halbfinale, aber noch kein Turnierbaum: genau der Stand, den der Spielplan sonst beim Öffnen nachzieht
        context.TurnierInstanzen.Add(new TurnierInstanz { Id = 1, Name = "Sommerturnier", SaisonOderJahr = "2027", Status = TurnierStatus.Laufend });
        SpielplanTestdaten.LigaMitFolgeKoRundeAnlegen(context, out _, out _);
        SpielplanTestdaten.LigaErgebnisSetzen(context, 1, 2, 1);
    }

    public async ValueTask DisposeAsync()
    {
        if (_umgebung is not null) await _umgebung.DisposeAsync();
    }

    // ── Schreiben ──────────────────────────────────

    [Fact]
    public async Task Speichern_ScheitertMitVerstaendlicherMeldung()
    {
        await using var sitzung = _umgebung.SitzungOeffnen(_helfer);
        var context = sitzung.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
        (await context.TurnierInstanzen.SingleAsync(Ct)).Name = "Geändert";

        await context.Invoking(c => c.SaveChangesAsync(Ct)).Should().ThrowAsync<KeinZugriffException>()
            .WithMessage(KeinZugriffException.NUR_LESEN);
        await context.Invoking(c => c.Spiele.ExecuteDeleteAsync(Ct)).Should().ThrowAsync<KeinZugriffException>();

        await UnveraendertAsync();
    }

    /// <summary>Am DbContext vorbei: Auch dann lehnt die Datenbank selbst ab.</summary>
    [Theory]
    [InlineData("DELETE FROM \"Spiele\"")]
    [InlineData("UPDATE \"TurnierInstanzen\" SET \"Name\" = 'Geändert'")]
    [InlineData("CREATE TABLE probe (id int)")]
    public async Task Datenbank_LehntJedeAenderungAb(string sql)
    {
        await using var sitzung = _umgebung.SitzungOeffnen(_helfer);
        var context = sitzung.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
        await context.Database.OpenConnectionAsync(Ct);
        await using var befehl = context.Database.GetDbConnection().CreateCommand();
        befehl.CommandText = sql;

        (await befehl.Invoking(b => b.ExecuteNonQueryAsync(Ct)).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be(PostgresErrorCodes.ReadOnlySqlTransaction);

        await UnveraendertAsync();
    }

    [Fact]
    public async Task Administrator_DarfWeiterSchreiben_AuchNachEinemHelferAufDemselbenServer()
    {
        await using (var helfer = _umgebung.SitzungOeffnen(_helfer))
            await helfer.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>().Spiele.CountAsync(Ct);

        await using var sitzung = _umgebung.SitzungOeffnen();
        var context = sitzung.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();

        (await context.Spiele.ExecuteUpdateAsync(s => s.SetProperty(x => x.Spielnummer, x => x.Spielnummer), Ct)).Should().BePositive();
    }

    // ── Lesen ──────────────────────────────────────

    /// <summary>Jede Seite des Menüs, mit allen Reitern: Keine meldet einen Fehler, und keine versucht zu schreiben.</summary>
    [Fact]
    public Task Helfer_OeffnetJedeSeiteOhneFehlerUndOhneSchreibversuch() => WieImCircuitAsync(async () =>
    {
        await using var sitzung = _umgebung.SitzungOeffnen(_helfer);
        var dienste = sitzung.ServiceProvider;
        dienste.GetRequiredService<AusgewaehlteTurnierInstanzService>().TurnierInstanzId = 1;
        var navigation = dienste.GetRequiredService<INavigationService>();
        var eintraege = dienste.GetRequiredService<MainViewModel>().NavigationsGruppen.SelectMany(g => g.Eintraege).ToList();
        eintraege.Should().HaveCountGreaterThan(5);

        foreach (var eintrag in eintraege)
        {
            await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)eintrag.Befehl).ExecuteAsync(null);
            var seite = navigation.AktuellesViewModel;
            seite.Should().BeOfType(eintrag.ZielTyp);
            Fehlermeldungen(seite).Should().BeEmpty(eintrag.Titel);
        }

        _warnungen.Texte.Should().BeEmpty();
    });

    /// <summary>Alle Reiter eines Turniers, dessen Baum fehlt oder veraltet ist: Beim Administrator zöge ihn schon das Laden
    /// der Spielliste nach, beim Helfer bleibt er stehen.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Helfer_LiestSpielplanBaumSimulationUndStatistik(bool veralteterBaum) => WieImCircuitAsync(async () =>
    {
        await BaumVorbereitenAsync(veralteterBaum);
        await using var sitzung = _umgebung.SitzungOeffnen(_helfer);
        var (seite, spielplan) = await TurnierOeffnenAsync(sitzung.ServiceProvider);

        foreach (var runde in spielplan.Runden.ToList())
        {
            spielplan.AusgewaehlteRunde = runde;
            await AbwartenAsync(seite);
            spielplan.Spiele.Should().HaveCount(runde.Id == 1 ? 6 : 2);
            spielplan.AusgewaehlteSpiel = spielplan.Spiele[0];
            await AbwartenAsync(seite, spielplan.AktivierenAsync);
        }
        for (int reiter = 0; reiter < seite.TabKoordinator.Tabs.Length; reiter++)
        {
            seite.TabKoordinator.AktiverTabIndex = reiter;
            await AbwartenAsync(seite);
            seite.TabKoordinator.BestaetigterTabIndex.Should().Be(reiter);
        }

        Fehlermeldungen(seite).Should().BeEmpty();
        _warnungen.Texte.Should().BeEmpty();
        (await KnotenAsync()).Should().Be(veralteterBaum ? 1 : 0, "der gespeicherte Baum bleibt, wie er ist");
        if (veralteterBaum) seite.SpielplanUndBaumTab.TurnierBaumVm.HatBaum.Should().BeTrue("er wird trotzdem gezeigt");
    });

    [Fact]
    public Task Administrator_ZiehtDenVeraltetenBaumAufDemselbenWegNach() => WieImCircuitAsync(async () =>
    {
        await BaumVorbereitenAsync(veraltet: true);
        await using var sitzung = _umgebung.SitzungOeffnen();
        var (seite, spielplan) = await TurnierOeffnenAsync(sitzung.ServiceProvider);

        spielplan.AusgewaehlteRunde = spielplan.Runden[^1];
        await AbwartenAsync(seite);
        await AbwartenAsync(seite, spielplan.AktivierenAsync);

        (await KnotenAsync()).Should().BeGreaterThan(1, "sonst prüft der Test des Helfers den falschen Weg");
    });

    // ── Hilfen ─────────────────────────────────────

    /// <summary>Ersetzt EF InMemory durch die Datenbankregistrierung der App.</summary>
    private void MitPostgres(IServiceCollection dienste)
    {
        dienste.RemoveAll<DbContextOptions<TurnierverwaltungDbContext>>();
        dienste.RemoveAll<IDbContextOptionsConfiguration<TurnierverwaltungDbContext>>();
        dienste.AddInfrastruktur(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Standard"] = datenbank.Verbindung }).Build());
        dienste.AddSingleton<IGeheimnisSchutz>(new GeheimnisSchutz(new EphemeralDataProtectionProvider()));
        dienste.AddSingleton<ILoggerProvider>(_warnungen);
    }

    private static async Task<(TurnierdurchfuehrungViewModel Seite, SpielplanViewModel Spielplan)> TurnierOeffnenAsync(IServiceProvider dienste)
    {
        dienste.GetRequiredService<AusgewaehlteTurnierInstanzService>().TurnierInstanzId = 1;
        var navigation = dienste.GetRequiredService<INavigationService>();
        await navigation.NavigiereZuAsync<TurnierdurchfuehrungViewModel>();
        var seite = (TurnierdurchfuehrungViewModel)navigation.AktuellesViewModel!;
        seite.SpielplanUndBaumTab.SpielplanVm.Runden.Should().HaveCount(2);
        return (seite, seite.SpielplanUndBaumTab.SpielplanVm);
    }

    /// <summary>Wartet, bis die im Hintergrund gestarteten Ladevorgänge der Seite durch sind, und führt danach
    /// <paramref name="aktion"/> unter demselben Schutz aus: Die Reiter teilen sich einen DbContext.</summary>
    private static Task AbwartenAsync(TurnierdurchfuehrungViewModel seite, Func<Task>? aktion = null) =>
        seite.TabKoordinator.SequenziellMitDbContextSchutzAsync(aktion ?? (() => Task.CompletedTask));

    /// <summary>Alles auf einem Faden, wie in einer Browser-Sitzung. Ohne das liefen die Fortsetzungen der Ladevorgänge
    /// nebeneinander auf demselben DbContext, und der Test blieb hängen (EF InMemory ist synchron und zeigt das nicht).</summary>
    private static Task WieImCircuitAsync(Func<Task> test) => Dispatcher.CreateDefault().InvokeAsync(test);

    /// <summary>Kein Baum oder einer mit nur einem der beiden Halbfinals.</summary>
    private async Task BaumVorbereitenAsync(bool veraltet)
    {
        await using var context = datenbank.NeuerContext();
        await context.Set<TurnierBaumKnoten>().ExecuteDeleteAsync(Ct);
        await context.TurnierBaeume.ExecuteDeleteAsync(Ct);
        if (!veraltet) return;
        context.TurnierBaeume.Add(new TurnierBaum
        {
            TurnierInstanzId = 1,
            Knoten = [new TurnierBaumKnoten { SpielId = 101, Runde = 1 }]
        });
        await context.SaveChangesAsync(Ct);
    }

    private async Task<int> KnotenAsync()
    {
        await using var context = datenbank.NeuerContext();
        return await context.Set<TurnierBaumKnoten>().CountAsync(Ct);
    }

    private async Task UnveraendertAsync()
    {
        await using var context = datenbank.NeuerContext();
        (await context.TurnierInstanzen.SingleAsync(Ct)).Name.Should().Be("Sommerturnier");
        (await context.Spiele.CountAsync(Ct)).Should().Be(8);
    }

    /// <summary>Die Fehlermeldungen der Seite und aller ViewModels darunter.</summary>
    private static List<string> Fehlermeldungen(object seite)
    {
        List<string> meldungen = [];
        Besuchen(seite, new HashSet<object>(ReferenceEqualityComparer.Instance), meldungen);
        return meldungen;
    }

    private static void Besuchen(object vm, HashSet<object> besucht, List<string> meldungen)
    {
        if (!besucht.Add(vm)) return;
        var eigenschaften = vm.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(e => e.GetIndexParameters().Length == 0);
        foreach (var eigenschaft in eigenschaften)
        {
            if (eigenschaft.Name == "Fehlermeldung")
            {
                if (eigenschaft.GetValue(vm) is string text) meldungen.Add($"{vm.GetType().Name}: {text}");
            }
            else if (IstViewModel(eigenschaft.PropertyType) && eigenschaft.GetValue(vm) is { } kind)
                Besuchen(kind, besucht, meldungen);
        }
    }

    private static bool IstViewModel(Type typ) =>
        typ.Namespace?.StartsWith("Fussballturnierverwaltung.Praesentation", StringComparison.Ordinal) == true
        && typ.IsClass && !typeof(IEnumerable).IsAssignableFrom(typ);

    /// <summary>Abgewiesene Schreibversuche und Fehler. Andere Warnungen nicht: Unter Last meldet die Diagnose langsame
    /// Abfragen.</summary>
    private sealed class WarnungsSammler : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> _texte = new();

        public IEnumerable<string> Texte => _texte;

        public ILogger CreateLogger(string categoryName) =>
            new Logger(_texte, categoryName == typeof(NurLesenSperre).FullName ? LogLevel.Warning : LogLevel.Error);

        public void Dispose() { }

        private sealed class Logger(ConcurrentQueue<string> texte, LogLevel ab) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => logLevel >= ab;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (IsEnabled(logLevel)) texte.Enqueue($"{formatter(state, exception)} {exception}");
            }
        }
    }
}
