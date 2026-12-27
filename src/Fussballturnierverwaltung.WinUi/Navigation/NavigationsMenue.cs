using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.WinUi.ViewModels;

namespace Fussballturnierverwaltung.WinUi.Navigation;

/// <summary>Das Menü der WinUI-Oberfläche: Titel, Reihenfolge und AutomationIds der Einträge (#521).</summary>
public class NavigationsMenue : INavigationsMenue
{
    public IReadOnlyList<NavigationsGruppe> Erstellen(INavigationService navigation) =>
    [
        Gruppe("Stammdaten",
            NavigationsEintrag.Erstellen<MannschaftenViewModel>(navigation, "Mannschaften", "Mannschaften"),
            NavigationsEintrag.Erstellen<LaenderUndVerbaendeViewModel>(navigation, "Länder & Verbände", "LaenderUndVerbaende"),
            NavigationsEintrag.Erstellen<RegelwerkeViewModel>(navigation, "Regelwerke", "Regelwerke"),
            NavigationsEintrag.Erstellen<RanglistenViewModel>(navigation, "Ranglisten", "Ranglisten")),
        Gruppe("Turniere",
            NavigationsEintrag.Erstellen<TurnierlisteViewModel>(navigation, "Turniere", "Turniere"),
            NavigationsEintrag.Erstellen<TurnierdurchfuehrungViewModel>(navigation, "Turnierdurchführung", "Turnierdurchfuehrung"),
            NavigationsEintrag.Erstellen<HelferZugaengeViewModel>(navigation, "Helfer-Zugänge", "HelferZugaenge", nurAdministrator: true)),
        Gruppe("Einzelspiel",
            NavigationsEintrag.Erstellen<EinzelspielSimulationsViewModel>(navigation, "Einzelspiel-Simulation", "EinzelspielSimulation")),
        Gruppe("Import / Export",
            NavigationsEintrag.Erstellen<ImportExportViewModel>(navigation, "Import / Export", "ImportExport")),
        Gruppe("Wartung",
            NavigationsEintrag.Erstellen<DatenbankwartungViewModel>(navigation, "Datenbankwartung", "Datenbankwartung"),
            NavigationsEintrag.Erstellen<WebZugangViewModel>(navigation, "Web-Zugang", "WebZugang")),
    ];

    private static NavigationsGruppe Gruppe(string titel, params NavigationsEintrag[] eintraege) =>
        new() { Titel = titel, Eintraege = [.. eintraege] };
}
