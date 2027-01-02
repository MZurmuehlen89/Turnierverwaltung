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
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Fussballturnierverwaltung.Application;

/// <summary>Registrierung der Fachdienste von Application (#780): ein Objektgraph für die App und für die
/// GUI-Tests, die ihren Ausgangszustand über dieselben Dienste aufbauen. Die ViewModels registriert <c>AddPraesentation</c> (#782), die Oberflächendienste
/// <c>DienstRegistrierung</c> in WinUi.</summary>
public static class FachdienstRegistrierung
{
    public static IServiceCollection AddFachdienste(this IServiceCollection services)
    {
        ValidatorenRegistrieren(services);
        StammdatenUndTurniereRegistrieren(services);
        AuslosungRegistrieren(services);
        TabelleUndSpielplanRegistrieren(services);
        SimulationUndAuswertungRegistrieren(services);
        ZugaengeRegistrieren(services);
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
        services.AddScoped<VerbandsQuoteValidator>();
        services.AddScoped<LandesQuoteValidator>();
        services.AddScoped<AuslosungsValidator>();
        services.AddScoped<RanglisteValidator>();
        services.AddScoped<SpielErgebnisValidator>();
        services.AddScoped<ImportValidator>();
        services.AddScoped<DatenbankVerbindungValidator>();
        services.AddScoped<BenutzerkontoValidator>();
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
        services.AddScoped<TurnierkopfSpeicherung>();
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
        services.AddScoped<EntscheidungsspielAutomatik>();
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

    /// <summary>Benutzer, Turnierteams und Anmeldung (#658, #847). Der <c>IGeheimnisSchutz</c> kommt aus der Infrastruktur, der
    /// <c>IAktuellerBenutzer</c> von der Oberfläche.</summary>
    private static void ZugaengeRegistrieren(IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ZugangsGeheimnisse>();
        services.AddScoped<ZugangsAnmeldung>();
        services.AddScoped<BenutzerkontoService>();
        services.AddScoped<AnmeldeProtokoll>();
        services.AddScoped<AnmeldeprotokollService>();
        services.AddScoped<ProtokollService>();
        services.AddSingleton<Protokollbremse>();
        services.AddScoped<TurnierzuordnungService>();
        services.AddScoped<Rechtepruefung>();
        services.AddSingleton<AdministratorLink>();
        services.AddSingleton<Fehlversuchssperre>();
    }
}
