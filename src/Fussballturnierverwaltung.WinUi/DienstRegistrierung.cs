using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.ImportExport;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Statistiken;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.WinUi.Dialoge;
using Fussballturnierverwaltung.WinUi.Navigation;
using Fussballturnierverwaltung.WinUi.ViewModels;
using Fussballturnierverwaltung.WinUi.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.WinUi;

/// <summary>Registrierung der Fachdienste, ViewModels und Oberflächendienste (#512).</summary>
public static class DienstRegistrierung
{
    public static IServiceCollection AddAnwendung(this IServiceCollection services, Zufallsquelle zufallsquelle)
    {
        ValidatorenRegistrieren(services);
        StammdatenUndTurniereRegistrieren(services);
        AuslosungRegistrieren(services);
        TabelleUndSpielplanRegistrieren(services);
        SimulationUndAuswertungRegistrieren(services);
        StammdatenViewModelsRegistrieren(services);
        AblaufViewModelsRegistrieren(services);
        OberflaecheRegistrieren(services, zufallsquelle);
        return services;
    }

    /// <summary>Validatoren (Mannschaften, #281; Länder &amp; Verbände, #282; Regelwerke, #283; Turniere/Vorlagen vereinheitlicht, #297).</summary>
    private static void ValidatorenRegistrieren(IServiceCollection services)
    {
        services.AddScoped<MannschaftValidator>();
        services.AddScoped<LandValidator>();
        services.AddScoped<VerbandValidator>();
        services.AddScoped<RegelwerkValidator>();
        services.AddScoped<TurnierValidator>();
        services.AddScoped<UebergangsregelValidator>();
        services.AddScoped<RundenPruefung>();
        services.AddScoped<VerbandsQuoteValidator>();
        services.AddScoped<LandesQuoteValidator>();
        services.AddScoped<AuslosungsValidator>();
        services.AddScoped<RanglisteValidator>();
        services.AddScoped<SpielErgebnisValidator>();
        services.AddScoped<ImportValidator>();
        services.AddScoped<DatenbankVerbindungValidator>();
    }

    /// <summary>Fachdienste für Stammdaten, Regelwerke und Turniere.</summary>
    private static void StammdatenUndTurniereRegistrieren(IServiceCollection services)
    {
        services.AddScoped<MannschaftService>();
        services.AddScoped<LandService>();
        services.AddScoped<VerbandService>();
        services.AddScoped<KoRegelwerkPruefung>();
        services.AddScoped<RegelwerkService>();
        services.AddScoped<TurnierInstanzService>();
        services.AddScoped<TurnierFortschrittService>();
        services.AddScoped<TurnierKlonService>();
        services.AddScoped<UebergangsregelService>();
        services.AddScoped<VerbandsQuoteService>();
        services.AddScoped<LandesQuoteService>();
        services.AddScoped<KontingentvorgabeService>();
    }

    /// <summary>Fachdienste der Auslosung.</summary>
    private static void AuslosungRegistrieren(IServiceCollection services)
    {
        services.AddScoped<AuslosungsPruefung>();
        services.AddScoped<AuslosungsVorbereitung>();
        services.AddScoped<AuslosungService>();
    }

    /// <summary>Tabelle, Statistik, Spielplan-Generatoren (<c>ISpielplanGenerator</c> mehrfach), Ergebnisse und Turnierbaum.</summary>
    private static void TabelleUndSpielplanRegistrieren(IServiceCollection services)
    {
        services.AddScoped<TabellenService>();
        services.AddScoped<StatistikService>();
        services.AddScoped<TurnierausgangService>();
        services.AddScoped<ISpielplanGenerator, RoundRobinGenerator>();
        services.AddScoped<ISpielplanGenerator, KoRundeGenerator>();
        services.AddScoped<ISpielplanGenerator, TopfLigaGenerator>();
        services.AddScoped<ISpielplanGenerator, SchweizerSystemGenerator>();
        services.AddScoped<SpielplanGeneratorFactory>();
        services.AddScoped<TabellenZwischenspeicher>();
        services.AddScoped<KoQuellverknuepfung>();
        services.AddScoped<PlatzhalterAufloesung>();
        services.AddScoped<QualifikantenAufloesung>();
        services.AddScoped<SpielplanService>();
        services.AddScoped<SchweizerRundenfolge>();
        services.AddScoped<FinaleAutomatik>();
        services.AddScoped<PlatzhalterKaskadeService>();
        services.AddScoped<IPlatzhalterKaskadeService>(sp => sp.GetRequiredService<PlatzhalterKaskadeService>());
        services.AddScoped<SpielplanVerlustVorschau>();
        services.AddScoped<SpielErgebnisService>();
        services.AddScoped<TurnierBaumService>();
        services.AddScoped<BracketLeser>();
        services.AddScoped<TabellenbedarfQuelle>();
    }

    /// <summary>Simulation, Ranglisten und Import/Export.</summary>
    private static void SimulationUndAuswertungRegistrieren(IServiceCollection services)
    {
        services.AddScoped<SimulationsService>();
        services.AddScoped<RanglisteService>();
        services.AddScoped<MannschaftenCsvService>();
        services.AddScoped<TurnierExportService>();
    }

    /// <summary>ViewModels der Runden, Stammdaten und Turniere.</summary>
    private static void StammdatenViewModelsRegistrieren(IServiceCollection services)
    {
        // RundenViewModel ist Datenhalter für Runden und Übergangsregeln (Issue #297/#348) — Scoped, damit
        // TurnierlisteViewModel innerhalb derselben Navigations-Scope dieselbe Instanz erhält.
        services.AddTransient<RundenFormularViewModel>();
        services.AddScoped<RundenViewModel>();

        // ViewModels (Transient = neuer Scope bei jeder Navigation)
        services.AddTransient<PlatzhalterViewModel>();
        services.AddTransient<MannschaftenViewModel>();
        services.AddTransient<LaenderUndVerbaendeViewModel>();
        services.AddTransient<LandEditorViewModel>();
        services.AddTransient<VerbandEditorViewModel>();
        services.AddTransient<RegelwerkeViewModel>();
        services.AddTransient<AuslosungsfilterViewModel>();
        services.AddTransient<TitelGastgeberViewModel>();
        services.AddTransient<TurnierQuotenViewModel>();
        services.AddTransient<TurnierkopfViewModel>();
        services.AddTransient<VorbelegungViewModel>();
        services.AddTransient<TurnierlisteViewModel>();
    }

    /// <summary>ViewModels von Auslosung, Spielplan, Simulation und Auswertung.</summary>
    private static void AblaufViewModelsRegistrieren(IServiceCollection services)
    {
        services.AddTransient<AuslosungViewModel>();
        services.AddTransient<AuslosungsTeilnehmerpool>();
        services.AddTransient<LostopfBefuellung>();
        services.AddTransient<TeilnehmerpoolVorbelegung>();
        services.AddTransient<SpielplanRundenKontext>();
        services.AddTransient<SpiellistenQuelle>();
        services.AddTransient<NeuGenerierungsRueckfrage>();
        services.AddTransient<SpielplanViewModel>();
        services.AddTransient<RundenTabellenViewModel>();
        services.AddTransient<TurnierBaumViewModel>();
        services.AddTransient<SpielplanUndBaumViewModel>();
        services.AddTransient<SimulationsViewModel>();
        services.AddTransient<TabellenVerlaufViewModel>();
        services.AddTransient<MannschaftsVerlaufViewModel>();
        services.AddTransient<StatistikViewModel>();
        services.AddTransient<TurnierdurchfuehrungViewModel>();
        services.AddTransient<RanglistenViewModel>();
        services.AddTransient<EinzelspielSimulationsViewModel>();
        services.AddTransient<ImportExportViewModel>();
        services.AddTransient<DatenbankwartungViewModel>();
        services.AddTransient<VerbindungsFormularViewModel>();
        services.AddTransient<SicherungViewModel>();
    }

    /// <summary>Navigation, Hauptfenster und Oberflächendienste.</summary>
    private static void OberflaecheRegistrieren(IServiceCollection services, Zufallsquelle zufallsquelle)
    {
        // Navigation & Hauptfenster
        // AusgewaehlteTurnierInstanzService (#299) haelt die Instanzauswahl geteilt zwischen "Turniere" und
        // "Turnierdurchführung" — zwingend Singleton, da NavigationService bei jeder Navigation den Scope
        // disposed und ein Scoped-Service die Auswahl beim Menüwechsel sofort verlieren würde.
        services.AddSingleton<AusgewaehlteTurnierInstanzService>();
        services.AddSingleton(zufallsquelle);
        services.AddSingleton<ThemeService>();
        // MainWindow braucht die konkrete Klasse (XamlRoot, Fenster); die ViewModels dieselbe Instanz als Schnittstelle (#610).
        services.AddSingleton<DialogService>();
        services.AddSingleton<IDialogService>(sp => sp.GetRequiredService<DialogService>());
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<INavigationsMenue, NavigationsMenue>();
        services.AddSingleton<MainViewModel>();
    }
}
