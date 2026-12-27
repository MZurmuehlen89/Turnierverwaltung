using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#850: Menüwechsel, während die offene Seite nach einem Reiterwechsel noch lädt. Nur Npgsql zeigt den Fehler:
/// Die Freigabe des DbContext mitten in einer Abfrage scheitert dort, EF InMemory hat keine laufenden Abfragen. Eine
/// Tabellensperre aus einer zweiten Verbindung hält die Abfrage der Seite an, bis der Test sie löst.</summary>
public sealed class SeitenwechselPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const int STATISTIK = 3;

    private sealed class ZielSeite : ViewModelBase;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Menuewechsel_WaehrendDerReiterLaedt_WartetUndMeldetKeinenFehler()
    {
        Assert.SkipUnless(datenbank.Verfuegbar, "Kein PostgreSQL erreichbar.");
        using var umgebung = new ViewModelUmgebung(dienste =>
            dienste.AddScoped(_ => datenbank.NeuerContext()).AddScoped<ZielSeite>());
        umgebung.Vorbereiten(ctx => ViewModelTestdaten.Turnier(ctx));
        umgebung.Erzeugen<AusgewaehlteTurnierInstanzService>().TurnierInstanzId = umgebung.Kontext.TurnierInstanzen
            .Single(i => i.Name == ViewModelTestdaten.TURNIERNAME).Id;

        var seite = await WegnavigierenWaehrendAsync<TurnierdurchfuehrungViewModel>(umgebung,
            """LOCK TABLE "TurnierInstanzen" IN ACCESS EXCLUSIVE MODE""", s => s.TabKoordinator.AktiverTabIndex = STATISTIK);

        seite.StatistikTab.Fehlermeldung.Should().BeNull();
    }

    [Fact]
    public async Task Menuewechsel_WaehrendDieBenutzerLaden_WartetUndMeldetKeinenFehler()
    {
        Assert.SkipUnless(datenbank.Verfuegbar, "Kein PostgreSQL erreichbar.");
        using var umgebung = new ViewModelUmgebung(dienste =>
            dienste.AddScoped(_ => datenbank.NeuerContext()).AddScoped<ZielSeite>());
        Task laden = Task.CompletedTask;

        await WegnavigierenWaehrendAsync<BenutzerViewModel>(umgebung,
            """LOCK TABLE "Benutzerkonten" IN ACCESS EXCLUSIVE MODE""", s => laden = s.AktivierenAsync());

        await laden;
    }

    /// <summary>Öffnet die Seite, startet ihr Laden gegen die Sperre und wählt dann einen anderen Menüpunkt.</summary>
    private async Task<T> WegnavigierenWaehrendAsync<T>(ViewModelUmgebung umgebung, string sperrbefehl, Action<T> laden)
        where T : ViewModelBase
    {
        var navigation = new NavigationService(
            umgebung.Erzeugen<IServiceScopeFactory>(), umgebung.Dialog, NullLogger<NavigationService>.Instance);
        await navigation.NavigiereZuAsync<T>();
        var seite = (T)navigation.AktuellesViewModel!;
        await using var sperre = datenbank.NeuerContext();
        await using var transaktion = await sperre.Database.BeginTransactionAsync(Ct);
        await sperre.Database.ExecuteSqlRawAsync(sperrbefehl, Ct);
        laden(seite);
        await AbfrageHaengtAsync();

        var wechsel = navigation.NavigiereZuAsync<ZielSeite>();
        await transaktion.RollbackAsync(Ct);
        await wechsel;

        navigation.AktuellesViewModel.Should().BeOfType<ZielSeite>();
        return seite;
    }

    /// <summary>Wartet, bis die Abfrage der Seite beim Server ankommt und an der Sperre hängt.</summary>
    private async Task AbfrageHaengtAsync()
    {
        await using var kontext = datenbank.NeuerContext();
        const string WARTENDE = """
            SELECT count(*)::int AS "Value" FROM pg_locks
            WHERE NOT granted AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
            """;
        while (await kontext.Database.SqlQueryRaw<int>(WARTENDE).SingleAsync(Ct) == 0) await Task.Delay(20, Ct);
    }
}
