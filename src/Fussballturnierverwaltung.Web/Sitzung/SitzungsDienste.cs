using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.JSInterop;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Registrierung der Dienste, die in WinUI Singletons sind und im Web je Sitzung gelten (#794).
/// <para>Ein Sitzungsdienst entsteht im Circuit-Scope; jeder Seiten-Scope derselben Sitzung bekommt dieselbe Instanz
/// (<see cref="SitzungsKontext"/>). Sitzungsdienste dürfen nicht <c>IDisposable</c>/<c>IAsyncDisposable</c> sein:
/// MS-DI gibt eine aus einer Fabrik gelieferte Instanz mit dem anfordernden Scope frei, also auch mit jedem
/// Seiten-Scope. Was freigegeben werden muss, bekommt eine Hülle (<see cref="SitzungsNavigation"/>).</para></summary>
public static class SitzungsDienste
{
    /// <summary>Die Sitzungsdienste, wie Seiten sie anfordern. Keiner davon ist freigebbar (Test K1).</summary>
    internal static readonly Type[] TYPEN =
    [
        typeof(INavigationService), typeof(IDialogService), typeof(WebDialogService),
        typeof(AusgewaehlteTurnierInstanzService), typeof(TurnierGruppenzustand), typeof(ThemeService), typeof(IThemeSpeicher), typeof(MainViewModel),
        typeof(IAktuellerBenutzer), typeof(SitzungsBenutzer), typeof(IServerAdresse),
    ];

    public static IServiceCollection AddSitzungsdienste(this IServiceCollection services)
    {
        services.AddScoped<SitzungsKontext>();
        // Nur von Bauteilen verwendet, die im Circuit-Scope liegen
        services.AddScoped<DateiUebertragung>();
        services.AddScoped<SitzungsScopeFabrik>();
        services.AddScoped<SitzungsAblauf>();
        services.AddScoped<CircuitHandler>(sp => sp.GetRequiredService<SitzungsAblauf>());

        // Nur im Circuit-Scope aufgelöst (über SitzungsNavigation), deshalb dort auch freigegeben (#794 K2)
        services.AddScoped(sp => new NavigationService(sp.GetRequiredService<SitzungsScopeFabrik>(),
            sp.GetRequiredService<IDialogService>(), sp.GetRequiredService<ILogger<NavigationService>>()));
        Sitzungsdienst<INavigationService>(services, sp => new SitzungsNavigation(sp.GetRequiredService<NavigationService>()));

        Sitzungsdienst(services, sp => new WebDialogService(sp.GetRequiredService<MudBlazor.IDialogService>(), sp.GetRequiredService<SitzungsAblauf>(),
            sp.GetRequiredService<IJSRuntime>(), sp.GetRequiredService<DateiUebertragung>()));
        Sitzungsdienst<IDialogService>(services, sp => sp.GetRequiredService<WebDialogService>());
        Sitzungsdienst(services, _ => new SitzungsBenutzer());
        Sitzungsdienst<IAktuellerBenutzer>(services, sp => sp.GetRequiredService<SitzungsBenutzer>());
        Sitzungsdienst(services, _ => new AusgewaehlteTurnierInstanzService());
        Sitzungsdienst(services, _ => new TurnierGruppenzustand());
        // NavigationManager gibt es nur im Circuit-Scope, die Seiten liegen in eigenen Scopes (#658)
        Sitzungsdienst<IServerAdresse>(services, sp => new BrowserAdresse(sp.GetRequiredService<NavigationManager>(), sp.GetService<Netzzugang>()));
        Sitzungsdienst(services, sp => new BrowserThemeSpeicher(sp.GetRequiredService<IJSRuntime>()));
        Sitzungsdienst<IThemeSpeicher>(services, sp => sp.GetRequiredService<BrowserThemeSpeicher>());
        Sitzungsdienst(services, sp => ActivatorUtilities.CreateInstance<ThemeService>(sp));
        Sitzungsdienst(services, sp => ActivatorUtilities.CreateInstance<MainViewModel>(sp));
        return services;
    }

    private static void Sitzungsdienst<T>(IServiceCollection services, Func<IServiceProvider, T> anlegen) where T : class =>
        services.AddScoped(sp => sp.GetRequiredService<SitzungsKontext>().Sitzung is { } sitzung
            ? sitzung.GetRequiredService<T>()
            : anlegen(sp));
}
