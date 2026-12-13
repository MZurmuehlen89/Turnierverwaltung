using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;

namespace Fussballturnierverwaltung.Web.Components.Shell;

/// <summary>Gegenstück zum <c>ViewModelTemplateSelector</c> der WinUi: ViewModel-Typ → Komponente.</summary>
public static class SeitenZuordnung
{
    private static readonly Dictionary<Type, Type> _seiten = new()
    {
        [typeof(RegelwerkeViewModel)] = typeof(RegelwerkeSeite),
        [typeof(TurnierdurchfuehrungViewModel)] = typeof(TurnierdurchfuehrungSeite),
    };

    public static Type? Komponente(ViewModelBase viewModel) => _seiten.GetValueOrDefault(viewModel.GetType());
}
