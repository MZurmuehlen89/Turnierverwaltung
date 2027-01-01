using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Fussballturnierverwaltung.WinUi.Views;

/// <summary>Popup-Turnierauswahl (#300-Nachbesserung) — Precedent: WPF <c>TurnierAuswahlDialog</c>. Nutzt
/// den bereits vorhandenen <see cref="TurnierTabKoordinator"/> direkt als DataContext (Suchbegriff/
/// Gruppenliste sind dort schon vorhanden), keine eigene ViewModel-Kopie nötig.</summary>
public sealed partial class TurnierAuswahlDialog : ContentDialog
{
    public TurnierAuswahlDialog(TurnierTabKoordinator tabKoordinator)
    {
        InitializeComponent();
        DataContext = tabKoordinator;
    }

    private TurnierGruppenliste Gruppenliste => ((TurnierTabKoordinator)DataContext).Gruppenliste;

    private void Liste_ItemClick(object sender, ItemClickEventArgs e) => TurnierListeBedienung.Klicken(Gruppenliste, e);

    private void Liste_PreviewKeyDown(object sender, KeyRoutedEventArgs e) => TurnierListeBedienung.Taste(Gruppenliste, sender, e);

    // Ein Doppelklick auf einen Gruppenkopf schließt den Dialog nicht (#551)
    private void ListView_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is TurnierListenzeile { IstGruppe: false }) Hide();
    }
}
