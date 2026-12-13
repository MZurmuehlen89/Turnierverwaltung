using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Spike #789, K3: zählt je Sitzung und Seite die Navigationen (= Aufrufe von <c>AktivierenAsync</c>) um den
/// unveränderten <see cref="NavigationService"/>.</summary>
public sealed class ZaehlendeNavigation(NavigationService innen, SitzungsKontext kontext) : INavigationService
{
    public ViewModelBase? AktuellesViewModel => innen.AktuellesViewModel;

    public event EventHandler? AktuellesViewModelGeaendert
    {
        add => innen.AktuellesViewModelGeaendert += value;
        remove => innen.AktuellesViewModelGeaendert -= value;
    }

    public async Task NavigiereZuAsync<TViewModel>(Action<TViewModel>? konfigurator = null) where TViewModel : ViewModelBase
    {
        var vorher = innen.AktuellesViewModel;
        await innen.NavigiereZuAsync(konfigurator);
        if (!ReferenceEquals(vorher, innen.AktuellesViewModel))
            SpikeZaehler.Aktiviert(kontext.Id, typeof(TViewModel).Name);
    }
}
