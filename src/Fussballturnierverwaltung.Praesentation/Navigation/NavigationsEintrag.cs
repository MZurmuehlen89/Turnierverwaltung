using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Application.Zugaenge;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.Navigation;

public partial class NavigationsEintrag : ObservableObject
{
    public required string Titel { get; init; }
    public required ICommand Befehl { get; init; }

    /// <summary>Kennung für automatisierte GUI-Tests (#521), Schema <c>Navigation.Ziel</c>.</summary>
    public required string AutomationId { get; init; }

    /// <summary>ViewModel-Typ der Seite, die dieser Eintrag öffnet (#269 K9) — daran erkennt das Menü, welcher
    /// Eintrag zur offenen Seite gehört, auch wenn die Seite aus dem Code geöffnet wurde.</summary>
    public required Type ZielTyp { get; init; }

    /// <summary>Nur im Menü, wer dieses Recht irgendwo hat (#659); <c>null</c>: für jeden Angemeldeten.</summary>
    public Berechtigung? Braucht { get; init; }

    /// <summary>Gehört die offene Seite zu diesem Eintrag? Genau ein Eintrag zugleich (#269 K9).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status))]
    private bool _istAktiv;

    /// <summary>UIA-<c>ItemStatus</c> für GUI-Tests: <c>Aktiv</c> beim Eintrag der offenen Seite, sonst leer.</summary>
    public string Status => IstAktiv ? "Aktiv" : string.Empty;

    /// <summary>Eintrag, der die Seite <typeparamref name="TViewModel"/> über den <see cref="INavigationService"/> öffnet.</summary>
    public static NavigationsEintrag Erstellen<TViewModel>(
        INavigationService navigation, string titel, string ziel, Berechtigung? braucht = null)
        where TViewModel : ViewModelBase
        => new()
        {
            Titel = titel,
            Braucht = braucht,
            AutomationId = $"Navigation.{ziel}",
            ZielTyp = typeof(TViewModel),
            Befehl = new AsyncRelayCommand(() => navigation.NavigiereZuAsync<TViewModel>()),
        };
}

public class NavigationsGruppe
{
    public required string Titel { get; init; }
    public required IReadOnlyList<NavigationsEintrag> Eintraege { get; init; }
}
