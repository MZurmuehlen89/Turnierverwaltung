using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Fussballturnierverwaltung.Web.Sitzung;

namespace Fussballturnierverwaltung.Web.Components.Shell;

/// <summary>Gegenstück zum <c>ViewModelTemplateSelector</c> der WinUi: ViewModel-Typ → Komponente. Für den
/// Bibliotheksvergleich (#789 d) gibt es die Regelwerke-Seite dreimal.</summary>
public static class SeitenZuordnung
{
    private static readonly Dictionary<Type, Type> _seiten = new()
    {
        [typeof(RegelwerkeViewModel)] = typeof(RegelwerkeSeite),
        [typeof(TurnierdurchfuehrungViewModel)] = typeof(TurnierdurchfuehrungSeite),
    };

    public static Type? Komponente(ViewModelBase viewModel, string variante) => (viewModel, variante) switch
    {
        (RegelwerkeViewModel, OberflaechenVariante.MUD) => typeof(RegelwerkeSeiteMud),
        (RegelwerkeViewModel, OberflaechenVariante.FLUENT) => typeof(RegelwerkeSeiteFluent),
        _ => _seiten.GetValueOrDefault(viewModel.GetType()),
    };
}
