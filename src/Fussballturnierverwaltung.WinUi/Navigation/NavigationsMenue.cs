using Fussballturnierverwaltung.Application.Zugaenge;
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
            NavigationsEintrag.Erstellen<MannschaftenViewModel>(navigation, "Mannschaften", "Mannschaften", Berechtigung.StammdatenVerwalten),
            NavigationsEintrag.Erstellen<LaenderUndVerbaendeViewModel>(navigation, "Länder & Verbände", "LaenderUndVerbaende", Berechtigung.StammdatenVerwalten),
            NavigationsEintrag.Erstellen<RegelwerkeViewModel>(navigation, "Regelwerke", "Regelwerke", Berechtigung.StammdatenVerwalten),
            NavigationsEintrag.Erstellen<RanglistenViewModel>(navigation, "Ranglisten", "Ranglisten", Berechtigung.StammdatenVerwalten)),
        Gruppe("Turniere",
            NavigationsEintrag.Erstellen<TurnierlisteViewModel>(navigation, "Turniere", "Turniere"),
            NavigationsEintrag.Erstellen<TurnierdurchfuehrungViewModel>(navigation, "Turnierdurchführung", "Turnierdurchfuehrung")),
        Gruppe("Einzelspiel",
            NavigationsEintrag.Erstellen<EinzelspielSimulationsViewModel>(navigation, "Einzelspiel-Simulation", "EinzelspielSimulation", Berechtigung.SimulationAusfuehren)),
        Gruppe("Import / Export",
            NavigationsEintrag.Erstellen<ImportExportViewModel>(navigation, "Import / Export", "ImportExport", Berechtigung.TurniereExportieren)),
        Gruppe("Administration",
            NavigationsEintrag.Erstellen<BenutzerViewModel>(navigation, "Benutzer", "Benutzer", Berechtigung.BenutzerVerwalten),
            NavigationsEintrag.Erstellen<AnmeldeprotokollViewModel>(navigation, "Anmeldeprotokoll", "Anmeldeprotokoll", Berechtigung.ProtokollAnsehen),
            NavigationsEintrag.Erstellen<DatenbankwartungViewModel>(navigation, "Datenbankwartung", "Datenbankwartung", Berechtigung.BenutzerVerwalten),
            NavigationsEintrag.Erstellen<WebZugangViewModel>(navigation, "Web-Zugang", "WebZugang", Berechtigung.BenutzerVerwalten)),
    ];

    private static NavigationsGruppe Gruppe(string titel, params NavigationsEintrag[] eintraege) =>
        new() { Titel = titel, Eintraege = [.. eintraege] };
}
