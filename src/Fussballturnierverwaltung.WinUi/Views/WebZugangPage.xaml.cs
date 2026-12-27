using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.System;

namespace Fussballturnierverwaltung.WinUi.Views;

public sealed partial class WebZugangPage : UserControl
{
    public WebZugangPage() => InitializeComponent();

    // Kein NavigateUri: Der Link meldet an, gilt einmal und entsteht deshalb erst beim Klick (#658)
    private async void ImBrowserOeffnen(object sender, RoutedEventArgs e)
    {
        if ((DataContext as WebZugangViewModel)?.NeuerAnmeldelink() is { } link) await Launcher.LaunchUriAsync(link);
    }
}
