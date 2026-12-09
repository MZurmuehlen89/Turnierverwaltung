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
using Fussballturnierverwaltung.WinUi.Dialoge;
using Fussballturnierverwaltung.WinUi.Helpers;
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
        // Validatoren & Services (Mannschaften, #281; Länder & Verbände, #282; Regelwerke, #283;
        // Turniere/Vorlagen vereinheitlicht, #297)
        services.AddScoped<MannschaftValidator>();
        services.AddScoped<LandValidator>();
        services.AddScoped<VerbandValidator>();
        services.AddScoped<RegelwerkValidator>();
        services.AddScoped<TurnierValidator>();
        services.AddScoped<UebergangsregelValidator>();
        services.AddScoped<VerbandsQuoteValidator>();
        services.AddScoped<LandesQuoteValidator>();
        services.AddScoped<AuslosungsValidator>();
        services.AddScoped<RanglisteValidator>();
        services.AddScoped<SpielErgebnisValidator>();
        services.AddScoped<ImportValidator>();
        services.AddScoped<DatenbankVerbindungValidator>();
        services.AddScoped<MannschaftService>();
        services.AddScoped<LandService>();
        services.AddScoped<VerbandService>();
        services.AddScoped<KoRegelwerkPruefung>();
        services.AddScoped<RegelwerkService>();
        services.AddScoped<TurnierInstanzService>();
        services.AddScoped<TurnierKlonService>();
        services.AddScoped<UebergangsregelService>();
        services.AddScoped<VerbandsQuoteService>();
        services.AddScoped<LandesQuoteService>();
        services.AddScoped<KontingentvorgabeService>();
        services.AddScoped<AuslosungsPruefung>();
        services.AddScoped<AuslosungsVorbereitung>();
        services.AddScoped<AuslosungService>();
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
        services.AddScoped<SimulationsService>();
        services.AddScoped<RanglisteService>();
        services.AddScoped<ImportExportService>();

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

        // Navigation & Hauptfenster
        // AusgewaehlteTurnierInstanzService (#299) haelt die Instanzauswahl geteilt zwischen "Turniere" und
        // "Turnierdurchführung" — zwingend Singleton, da NavigationService bei jeder Navigation den Scope
        // disposed und ein Scoped-Service die Auswahl beim Menüwechsel sofort verlieren würde.
        services.AddSingleton<AusgewaehlteTurnierInstanzService>();
        services.AddSingleton(zufallsquelle);
        services.AddSingleton<ThemeService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<MainViewModel>();
        return services;
    }
}
