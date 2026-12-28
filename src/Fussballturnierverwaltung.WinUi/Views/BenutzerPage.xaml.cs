using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Fussballturnierverwaltung.WinUi.Views;

public sealed partial class BenutzerPage : UserControl
{
    public BenutzerPage() => InitializeComponent();

    private void Formular_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (DataContext is BenutzerViewModel { EingabeFrei: false }) e.Handled = true;
    }
}
