using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Fussballturnierverwaltung.Praesentation;

/// <summary>Registrierung der ViewModels von Praesentation (#782): ein Objektgraph für die App und für die
/// ViewModel-Tests. Die Host-ViewModels (Datenbankwartung, Verbindungsformular, Sicherung), die Navigation und
/// die Oberflächendienste bleiben bei <c>DienstRegistrierung</c> in WinUi.</summary>
#pragma warning disable S1200 // Kompositionswurzel: nennt jedes ViewModel genau einmal
public static class PraesentationsRegistrierung
#pragma warning restore S1200
{
    public static IServiceCollection AddPraesentation(this IServiceCollection services)
    {
        StammdatenViewModelsRegistrieren(services);
        AblaufViewModelsRegistrieren(services);
        return services;
    }

    /// <summary>ViewModels der Runden, Stammdaten und Turniere.</summary>
    private static void StammdatenViewModelsRegistrieren(IServiceCollection services)
    {
        // RundenViewModel ist Datenhalter für Runden und Übergangsregeln (Issue #297/#348) — Scoped, damit
        // TurnierlisteViewModel innerhalb derselben Navigations-Scope dieselbe Instanz erhält.
        services.AddTransient<RundenFormularViewModel>();
        services.AddScoped<RundenViewModel>();
        services.AddScoped<RundenPruefung>();

        // ViewModels (Transient = neuer Scope bei jeder Navigation)
        services.AddTransient<PlatzhalterViewModel>();
        services.AddTransient<ProtokollViewModel>();
        services.AddTransient<KonfliktViewModel>();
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
        services.AddTransient<TurnierteamViewModel>();
        services.AddTransient<TurnierteamViewModel>();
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
        services.AddTransient<SpielplanErsetzenRueckfrage>();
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
        services.AddTransient<RanglistenStammdaten>();
        services.AddTransient<EinzelspielSimulationsViewModel>();
        services.AddTransient<EinzelspielStammdaten>();
        services.AddTransient<ImportExportViewModel>();
        services.AddTransient<WebZugangViewModel>();
        services.AddTransient<NetzfreigabeViewModel>();
        services.AddTransient<AnmeldeprotokollViewModel>();
        services.AddTransient<BenutzerViewModel>();
        services.AddTransient<BenutzerFormularViewModel>();
        services.AddTransient<ZuordnungslisteViewModel>();
        services.AddTransient<ZugangCodeViewModel>();
        services.AddTransient<EinrichtungViewModel>();
    }
}
