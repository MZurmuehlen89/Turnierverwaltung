using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Infrastructure.Datenbankserver;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Infrastructure.Seed;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Fussballturnierverwaltung.Infrastructure.Webzugang;
using Fussballturnierverwaltung.Infrastructure.Zugaenge;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Infrastructure.Erweiterungen;

public static class InfrastrukturErweiterungen
{
    public static IServiceCollection AddInfrastruktur(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Diagnose für DbContext-Kollisionen/langsame Abfragen (#317/#338-Folgefund) — Singleton, da sie ihren
        // Zustand pro DbContext-Instanz selbst verwaltet; KollisionenUeberwachen() startet der WinUi-Startpfad.
        services.AddSingleton<DbZugriffsDiagnose>();
        // DB-Anteil je Vorgang im Ablaufprotokoll (#49) — Singleton aus demselben Grund: der Zustand hängt je Befehl/Verbindung/Kontext an der Instanz.
        services.AddSingleton<DbAnteilErfassung>();
        // Verbindung aus den Einstellungen, eine Vorgabe aus der Konfiguration hat Vorrang (GUI-Tests, #49).
        services.TryAddSingleton<EinstellungenService>();
        services.AddSingleton(sp => new Verbindungseinstellung(sp.GetRequiredService<EinstellungenService>(), configuration));
        services.AddSingleton<NurLesenSperre>();
        services.AddDbContext<TurnierverwaltungDbContext>(DbContextEinrichten);

        services.AddSingleton(SeedBildQuelle.Eingebettet);
        services.AddScoped<SeedDatenService>();
        services.AddScoped<DatenbankWartungService>();
        // Je Aufruf neu gesucht: Wer die Werkzeuge nach der Fehlermeldung installiert, muss die App nicht neu starten.
        services.AddTransient(sp => PostgresWerkzeuge.Standard(
            sp.GetRequiredService<Verbindungseinstellung>().Anzeigen().EigenerServer
                ? sp.GetRequiredService<DatenbankserverProgramme>().Ordner()
                : null));
        services.AddScoped<DatenbankSicherungService>();
        services.AddEigenenDatenbankserver(configuration);
        services.AddWebZugang(configuration);
        GeheimnisSchutz.Registrieren(services, Datenpfade.Schluessel);

        services.AddRepositories();

        return services;
    }

    /// <summary>Läuft je Scope: Der Benutzer steht fest, bevor seine Seite den ersten DbContext anfordert (#658).</summary>
    private static void DbContextEinrichten(IServiceProvider sp, DbContextOptionsBuilder options)
    {
        var verbindung = sp.GetRequiredService<Verbindungseinstellung>().Verbindungszeichenfolge();
        var benutzer = sp.GetRequiredService<IAktuellerBenutzer>();
        bool nurLesen = benutzer.Aktuell.NurLesen;
        options.UseNpgsql(nurLesen ? NurLesenSperre.Verbindung(verbindung) : verbindung)
            .AddInterceptors(sp.GetRequiredService<DbZugriffsDiagnose>(), sp.GetRequiredService<DbAnteilErfassung>());
        if (nurLesen)
            options.AddInterceptors(sp.GetRequiredService<NurLesenSperre>());
        else if (benutzer.Aktuell.Art == BenutzerArt.Helfer)
            options.AddInterceptors(new Turniersperre(benutzer, sp.GetRequiredService<ILogger<Turniersperre>>()));
    }

    /// <summary>Der eigene Datenbankserver der App (#52). Singleton: Die Instanz hält ihre Sperrdatei bis zum
    /// Programmende.</summary>
    private static void AddEigenenDatenbankserver(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton(new DatenbankserverProgramme(configuration, AppContext.BaseDirectory));
        services.AddSingleton<IDatenbankEinrichtung>(sp => new DatenbankEinrichtung(
            sp.GetRequiredService<Verbindungseinstellung>(),
            sp.GetRequiredService<DatenbankserverProgramme>(),
            async ct =>
            {
                await using var scope = sp.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<DatenbankWartungService>().PruefenUndErgaenzenAsync(ct);
            },
            Datenpfade.Datenbankserver,
            sp.GetRequiredService<ILogger<DatenbankEinrichtung>>()));
    }

    /// <summary>Der Web-Server neben der App (#52). Singleton: Er läuft unabhängig von den Seiten.</summary>
    private static void AddWebZugang(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IWebServer>(sp => new WebServerProzess(
            sp.GetRequiredService<Verbindungseinstellung>(),
            configuration,
            AppContext.BaseDirectory,
            Datenpfade.Basis,
            sp.GetRequiredService<ILogger<WebServerProzess>>()));
        services.AddSingleton<WebZugang>();
        AddNetzfreigabe(services, configuration);
    }

    /// <summary>Die Freigabe des Web-Zugangs im Netz (#843).</summary>
    private static void AddNetzfreigabe(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<INetzwerk, WindowsNetzwerk>();
        services.AddSingleton<IFirewall>(sp => new WindowsFirewall(
            () => WebProgramm.Finden(configuration, AppContext.BaseDirectory),
            sp.GetRequiredService<ILogger<WindowsFirewall>>()));
        services.AddSingleton<IZertifikatAblage>(sp => new Zertifikatablage(
            sp.GetRequiredService<EinstellungenService>(), Datenpfade.Zertifikate));
        // Gesperrt, bis Name und Zertifikat in der App eingerichtet werden können (#843 Teil B)
        services.AddSingleton(new Freigabesperre(Aktiv: true));
        services.AddSingleton<Freigabevoraussetzungen>();
        services.AddSingleton<Netzfreigabe>();
    }

    /// <summary>Die Repositories ohne Npgsql-Anbindung (#782): die ViewModel-Tests hängen sie an einen DbContext
    /// auf EF InMemory, ohne die Npgsql-Registrierung aus <see cref="AddInfrastruktur"/> wieder zu entfernen.</summary>
    public static IServiceCollection AddRepositories(this IServiceCollection services)
    {
        // Stammdaten-Repositories
        services.AddScoped<IMannschaftRepository, MannschaftRepository>();
        services.AddScoped<ILandRepository, LandRepository>();
        services.AddScoped<IVerbandRepository, VerbandRepository>();

        // Turniere-Repositories
        services.AddScoped<ITurnierInstanzRepository, TurnierInstanzRepository>();
        services.AddScoped<IRegelwerkRepository, RegelwerkRepository>();
        services.AddScoped<IRankingRegelSetRepository, RankingRegelSetRepository>();
        services.AddScoped<IRankingRegelRepository, RankingRegelRepository>();

        // Spielplan-Repositories
        services.AddScoped<ISpielRepository, SpielRepository>();
        services.AddScoped<ITurnierRundeRepository, TurnierRundeRepository>();
        services.AddScoped<IUebergangsregelRepository, UebergangsregelRepository>();
        services.AddScoped<IVerbandsQuoteRepository, VerbandsQuoteRepository>();
        services.AddScoped<ILandesQuoteRepository, LandesQuoteRepository>();

        // Auslosungs-Repository
        services.AddScoped<IAuslosungRepository, AuslosungRepository>();

        // Turnierbaum-Repository
        services.AddScoped<ITurnierBaumRepository, TurnierBaumRepository>();

        // Simulations-Repository
        services.AddScoped<ISimulationsLaufRepository, SimulationsLaufRepository>();

        // Ranglisten-Repository
        services.AddScoped<IRanglisteRepository, RanglisteRepository>();

        // Zugänge der Helfer (#658)
        services.AddScoped<IBenutzerkontoRepository, BenutzerkontoRepository>();
        services.AddScoped<IAnmeldeprotokollRepository, AnmeldeprotokollRepository>();
        services.AddScoped<ITurnierzuordnungRepository, TurnierzuordnungRepository>();
        services.AddScoped<ITurnierHerkunft, TurnierHerkunft>();

        services.AddScoped<IAblaufsperre, Ablaufsperre>();

        return services;
    }
}
