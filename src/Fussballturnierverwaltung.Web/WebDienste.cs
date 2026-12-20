using Fussballturnierverwaltung.Application;
using Fussballturnierverwaltung.Application.Zufall;
using Fussballturnierverwaltung.Praesentation;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Bilder;
using Fussballturnierverwaltung.Web.Sitzung;
using MudBlazor.Services;

namespace Fussballturnierverwaltung.Web;

/// <summary>Registrierung der Fachdienste, ViewModels und Sitzungsdienste der Web-Oberfläche (#794), das Gegenstück zu
/// <c>DienstRegistrierung</c> in WinUi. Infrastructure registriert der Start (<c>AddInfrastruktur</c>), damit die Tests
/// denselben Graphen auf EF InMemory aufbauen können.</summary>
public static class WebDienste
{
    public static IServiceCollection AddWebOberflaeche(this IServiceCollection services, Zufallsquelle zufallsquelle)
    {
        services.AddFachdienste();
        services.AddPraesentation();
        services.AddSingleton(zufallsquelle);
        // TV-Modus und Ziehung von Hand folgen mit #802
        services.AddSingleton(new ZiehungsFaehigkeit(Vorhanden: false));
        // Für den ganzen Server: /bild/{schlüssel} wird außerhalb der Circuits abgerufen (#797)
        services.AddSingleton<BildAblage>();
        services.AddSingleton<INavigationsMenue, WebNavigationsMenue>();
        // Je Sitzung: Dialoge, Popover, Schnellmeldungen der Bibliothek
        services.AddMudServices();
        services.AddSitzungsdienste();
        return services;
    }
}
