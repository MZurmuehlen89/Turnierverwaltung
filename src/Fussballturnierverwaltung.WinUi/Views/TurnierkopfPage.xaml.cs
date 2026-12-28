using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Fussballturnierverwaltung.WinUi.Views;

public sealed partial class TurnierkopfPage : UserControl
{
    public TurnierkopfPage()
    {
        InitializeComponent();
    }

    private void Formular_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (DataContext is TurnierkopfViewModel { EingabeGesperrt: true }) e.Handled = true;
    }
}
