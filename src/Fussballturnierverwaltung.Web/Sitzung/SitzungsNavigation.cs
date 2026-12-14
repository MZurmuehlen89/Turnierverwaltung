using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Der <see cref="INavigationService"/> einer Sitzung, wie ihn Seiten und <c>MainViewModel</c> bekommen (#794).
/// <para>Bewusst <b>nicht</b> freigebbar: MS-DI gibt eine aus einer Fabrik gelieferte Instanz mit dem Scope frei, der
/// sie angefordert hat. Bekäme ein Seiten-Scope den <see cref="NavigationService"/> selbst (<c>IAsyncDisposable</c>),
/// gäbe er ihn beim nächsten Seitenwechsel frei. Freigegeben wird der <see cref="NavigationService"/> nur vom
/// Circuit-Scope, der ihn angelegt hat.</para></summary>
internal sealed class SitzungsNavigation(NavigationService navigation) : INavigationService
{
    public ViewModelBase? AktuellesViewModel => navigation.AktuellesViewModel;

    public event EventHandler? AktuellesViewModelGeaendert
    {
        add => navigation.AktuellesViewModelGeaendert += value;
        remove => navigation.AktuellesViewModelGeaendert -= value;
    }

    public Task NavigiereZuAsync<TViewModel>(Action<TViewModel>? konfigurator = null) where TViewModel : ViewModelBase
        => navigation.NavigiereZuAsync(konfigurator);
}
