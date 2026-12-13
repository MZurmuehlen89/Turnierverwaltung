using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Spike #789, Frage a): Registrierung der Dienste, die in WinUI Singletons sind und im Web je Sitzung
/// gelten.</summary>
public static class SitzungsDienste
{
    public static IServiceCollection AddSitzungsdienste(this IServiceCollection services, bool gegenprobeSingletons = false)
    {
        if (gegenprobeSingletons) return SingletonsWieWinUi(services);
        services.AddScoped<SitzungsKontext>();
        services.AddScoped<SitzungsScopeFabrik>();
        services.AddScoped<SitzungsAktivitaet>();
        services.AddScoped<CircuitHandler>(sp => sp.GetRequiredService<SitzungsAktivitaet>());
        services.AddSingleton<INavigationsMenue, WebNavigationsMenue>();

        Sitzungsdienst(services, _ => new WebDialogService());
        Sitzungsdienst<IDialogService>(services, sp => sp.GetRequiredService<WebDialogService>());
        Sitzungsdienst(services, _ => new AusgewaehlteTurnierInstanzService());
        // Hell/Dunkel je Sitzung. ThemeService liest beim Anlegen und schreibt beim Umschalten einstellungen.json:
        // im Web ein gemeinsamer Speicher für alle Browser (Befund, im Grundgerüst ersetzen).
        Sitzungsdienst(services, sp => ActivatorUtilities.CreateInstance<ThemeService>(sp));
        Sitzungsdienst<INavigationService>(services, sp => new ZaehlendeNavigation(
            new NavigationService(sp.GetRequiredService<SitzungsScopeFabrik>(), sp.GetRequiredService<IDialogService>(),
                sp.GetRequiredService<ILogger<NavigationService>>()),
            sp.GetRequiredService<SitzungsKontext>()));
        Sitzungsdienst(services, sp => ActivatorUtilities.CreateInstance<MainViewModel>(sp));
        return services;
    }

    /// <summary>Gegenprobe zu K2: dieselben Dienste als Singleton wie in WinUi – alle Browser teilen sie.</summary>
    private static IServiceCollection SingletonsWieWinUi(IServiceCollection services)
    {
        services.AddScoped<SitzungsKontext>();
        services.AddScoped<SitzungsAktivitaet>();
        services.AddScoped<CircuitHandler>(sp => sp.GetRequiredService<SitzungsAktivitaet>());
        services.AddSingleton<INavigationsMenue, WebNavigationsMenue>();
        services.AddSingleton<WebDialogService>();
        services.AddSingleton<IDialogService>(sp => sp.GetRequiredService<WebDialogService>());
        services.AddSingleton<AusgewaehlteTurnierInstanzService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<MainViewModel>();
        return services;
    }

    /// <summary>Im Circuit-Scope wird der Dienst angelegt, in jedem Seiten-Scope kommt dieselbe Instanz aus der
    /// Sitzung. Achtung: MS-DI gibt ein über eine Fabrik geliefertes <c>IDisposable</c> mit dem Scope frei, der die
    /// Fabrik aufgerufen hat – Sitzungsdienste dürfen deshalb nicht <c>IDisposable</c> sein (oder brauchen eine Hülle).</summary>
    private static void Sitzungsdienst<T>(IServiceCollection services, Func<IServiceProvider, T> anlegen) where T : class =>
        services.AddScoped(sp => sp.GetRequiredService<SitzungsKontext>().Sitzung is { } sitzung
            ? sitzung.GetRequiredService<T>()
            : anlegen(sp));
}
