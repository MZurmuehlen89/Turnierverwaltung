using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Fussballturnierverwaltung.WinUi.Views;

public sealed partial class TurnierteamPage : UserControl
{
    public TurnierteamPage() => InitializeComponent();

    private void Formular_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (DataContext is TurnierteamViewModel { EingabeFrei: false }) e.Handled = true;
    }
}
