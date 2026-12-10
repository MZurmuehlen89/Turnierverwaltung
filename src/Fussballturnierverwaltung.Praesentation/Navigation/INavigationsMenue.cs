namespace Fussballturnierverwaltung.Praesentation.Navigation;

/// <summary>Liefert die Gruppen und Einträge des Navigationsmenüs (#610): welche Seiten es gibt, entscheidet die
/// Oberfläche — <c>MainViewModel</c> kennt nur das Menü, nicht seine Ziele (die Datenbankwartung bleibt in WinUi, E1).</summary>
public interface INavigationsMenue
{
    IReadOnlyList<NavigationsGruppe> Erstellen(INavigationService navigation);
}
