using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.System;

namespace Fussballturnierverwaltung.WinUi.Views;

public sealed partial class WebZugangPage : UserControl
{
    // Netzart und Firewall-Regel ändern sich, ohne dass Windows es meldet (#843)
    private static readonly TimeSpan _pruefabstand = TimeSpan.FromSeconds(3);
    private readonly DispatcherTimer _wache = new() { Interval = _pruefabstand };
    private Window? _fenster;

    public WebZugangPage()
    {
        InitializeComponent();
        _wache.Tick += Pruefen;
        Loaded += Geladen;
        Unloaded += Entladen;
    }

    private void Geladen(object sender, RoutedEventArgs e)
    {
        _fenster = ((App)Microsoft.UI.Xaml.Application.Current).Hauptfenster;
        if (_fenster is not null) _fenster.Activated += FensterAktiviert;
        _wache.Start();
    }

    private void Entladen(object sender, RoutedEventArgs e)
    {
        _wache.Stop();
        if (_fenster is not null) _fenster.Activated -= FensterAktiviert;
    }

    private void FensterAktiviert(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState != WindowActivationState.Deactivated) Pruefen(sender, args);
    }

    private async void Pruefen(object? sender, object e)
    {
        if ((DataContext as WebZugangViewModel)?.Netzwerk is { } netzwerk) await netzwerk.PruefenAsync();
    }

    private async void NetzEinstellungenOeffnen(object sender, RoutedEventArgs e) =>
        await Launcher.LaunchUriAsync(new Uri("ms-settings:network-status"));

    // Kein NavigateUri: Der Link meldet an, gilt einmal und entsteht deshalb erst beim Klick (#658)
    private async void ImBrowserOeffnen(object sender, RoutedEventArgs e)
    {
        if ((DataContext as WebZugangViewModel)?.NeuerAnmeldelink() is { } link) await Launcher.LaunchUriAsync(link);
    }
}
