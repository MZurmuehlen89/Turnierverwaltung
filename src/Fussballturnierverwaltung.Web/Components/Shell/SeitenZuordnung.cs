using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;

namespace Fussballturnierverwaltung.Web.Components.Shell;

/// <summary>Gegenstück zum <c>ViewModelTemplateSelector</c> der WinUI: ViewModel-Typ → Komponente der Seite (#794).
/// Eine Seite kommt hierher, sobald es ihre Komponente gibt; das Menü (<c>WebNavigationsMenue</c>) bietet nur Seiten
/// an, die das Web schon hat.</summary>
public static class SeitenZuordnung
{
    private static readonly Dictionary<Type, Type> _seiten = new()
    {
        [typeof(RegelwerkeViewModel)] = typeof(RegelwerkeSeite),
        [typeof(MannschaftenViewModel)] = typeof(MannschaftenSeite),
        [typeof(LaenderUndVerbaendeViewModel)] = typeof(LaenderUndVerbaendeSeite),
        [typeof(RanglistenViewModel)] = typeof(RanglistenSeite),
        [typeof(TurnierlisteViewModel)] = typeof(TurniereSeite),
        [typeof(TurnierdurchfuehrungViewModel)] = typeof(TurnierdurchfuehrungSeite),
        [typeof(EinzelspielSimulationsViewModel)] = typeof(EinzelspielSeite),
        [typeof(ImportExportViewModel)] = typeof(ImportExportSeite),
        [typeof(BenutzerViewModel)] = typeof(BenutzerSeite),
        [typeof(AnmeldeprotokollViewModel)] = typeof(AnmeldeprotokollSeite),
    };

    public static Type? Komponente(Type viewModelTyp) => _seiten.GetValueOrDefault(viewModelTyp);
}
