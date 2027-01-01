using Fussballturnierverwaltung.Application;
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
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Praesentation;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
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
        services.AddFachdienste();
        services.AddPraesentation();
        HostViewModelsRegistrieren(services);
        OberflaecheRegistrieren(services, zufallsquelle);
        return services;
    }

    /// <summary>Host-ViewModels, die WinUi-Typen brauchen und deshalb nicht in Praesentation liegen.</summary>
    private static void HostViewModelsRegistrieren(IServiceCollection services)
    {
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
        services.AddSingleton<TurnierGruppenzustand>();
        services.AddSingleton<IAktuellerBenutzer, HostBenutzer>();
        services.AddSingleton<IServerAdresse, WebServerAdresse>();
        services.AddSingleton(zufallsquelle);
        services.AddSingleton<IThemeSpeicher, EinstellungenThemeSpeicher>();
        services.AddSingleton<ThemeService>();
        // MainWindow braucht die konkrete Klasse (XamlRoot, Fenster); die ViewModels dieselbe Instanz als Schnittstelle (#610).
        services.AddSingleton<DialogService>();
        services.AddSingleton<IDialogService>(sp => sp.GetRequiredService<DialogService>());
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<INavigationsMenue, NavigationsMenue>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<BeendenRueckfrage>();
    }
}
