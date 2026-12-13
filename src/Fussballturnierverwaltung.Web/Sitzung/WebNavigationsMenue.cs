using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Spike #789: Menü der Web-Oberfläche, nur die Seiten des Spikes, ohne Datenbankwartung (E1 aus #610).</summary>
public sealed class WebNavigationsMenue : INavigationsMenue
{
    public IReadOnlyList<NavigationsGruppe> Erstellen(INavigationService navigation) =>
    [
        new()
        {
            Titel = "Stammdaten",
            Eintraege = [NavigationsEintrag.Erstellen<RegelwerkeViewModel>(navigation, "Regelwerke", "Regelwerke")],
        },
        new()
        {
            Titel = "Turniere",
            Eintraege = [NavigationsEintrag.Erstellen<TurnierdurchfuehrungViewModel>(navigation, "Turnierdurchführung", "Turnierdurchfuehrung")],
        },
    ];
}
