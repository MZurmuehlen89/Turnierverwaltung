using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Das Menü der Web-Oberfläche: nur Seiten, die es im Web schon gibt (#611). Titel und Kennungen wie in WinUI
/// (<c>Navigation.Ziel</c>), damit beide Testprojekte dieselben Namen nutzen.</summary>
public sealed class WebNavigationsMenue : INavigationsMenue
{
    public IReadOnlyList<NavigationsGruppe> Erstellen(INavigationService navigation) =>
    [
        Stammdaten(navigation),
        new()
        {
            Titel = "Turniere",
            Eintraege =
            [
                NavigationsEintrag.Erstellen<TurnierlisteViewModel>(navigation, "Turniere", "Turniere"),
                NavigationsEintrag.Erstellen<TurnierdurchfuehrungViewModel>(navigation, "Turnierdurchführung", "Turnierdurchfuehrung"),
            ],
        },
        new()
        {
            Titel = "Einzelspiel",
            Eintraege =
            [
                NavigationsEintrag.Erstellen<EinzelspielSimulationsViewModel>(navigation, "Einzelspiel-Simulation", "EinzelspielSimulation"),
            ],
        },
        new()
        {
            Titel = "Import / Export",
            Eintraege =
            [
                NavigationsEintrag.Erstellen<ImportExportViewModel>(navigation, "Import / Export", "ImportExport"),
            ],
        },
        new()
        {
            Titel = "Administration",
            Eintraege =
            [
                NavigationsEintrag.Erstellen<BenutzerViewModel>(navigation, "Benutzer", "Benutzer", nurAdministrator: true),
            ],
        },
    ];

    private static NavigationsGruppe Stammdaten(INavigationService navigation) => new()
    {
        Titel = "Stammdaten",
        Eintraege =
        [
            NavigationsEintrag.Erstellen<MannschaftenViewModel>(navigation, "Mannschaften", "Mannschaften"),
            NavigationsEintrag.Erstellen<LaenderUndVerbaendeViewModel>(navigation, "Länder & Verbände", "LaenderUndVerbaende"),
            NavigationsEintrag.Erstellen<RegelwerkeViewModel>(navigation, "Regelwerke", "Regelwerke"),
            NavigationsEintrag.Erstellen<RanglistenViewModel>(navigation, "Ranglisten", "Ranglisten"),
        ],
    };
}
