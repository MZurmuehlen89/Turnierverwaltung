using System.Diagnostics;
using System.Runtime.InteropServices;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.WinUi.ViewModels;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace Fussballturnierverwaltung.WinUi.Views;

/// <summary>Startfenster, wenn beim Start keine Datenbankverbindung zustande kommt (#49): Auswahl und Einrichtung des
/// eigenen Servers (#52) oder dieselben Felder wie auf der Seite „Datenbankwartung“. Eingerichtet oder verbunden geht
/// der Start weiter, „Beenden“ oder Schließen bricht ab. Das Ergebnis liefert <see cref="ErgebnisAsync"/>.</summary>
public sealed partial class VerbindungsFenster : Window
{
    private const int BREITE = 600;
    private const int HOEHE = 640;

    // Legt der Installer neben die App; aus dem Build-Ordner gibt es sie nicht
    private static readonly string _anleitung = Path.Combine(AppContext.BaseDirectory, "Anleitung.html");

    private readonly EinrichtungViewModel _einrichtung;
    private readonly VerbindungsFormularViewModel _formular;
    private readonly TaskCompletionSource<bool> _ergebnis = new();
    private bool _geschlossen;

    public VerbindungsFenster(
        EinrichtungViewModel einrichtung, VerbindungsFormularViewModel formular, string ursache, ThemeModus theme)
    {
        InitializeComponent();
        AnleitungKnopf.Visibility = File.Exists(_anleitung) ? Visibility.Visible : Visibility.Collapsed;
        Wurzel.RequestedTheme = theme == ThemeModus.Hell ? ElementTheme.Light : ElementTheme.Dark;
        _einrichtung = einrichtung;
        Wurzel.DataContext = einrichtung;
        _formular = formular;
        _formular.Fehlermeldung = ursache;
        Felder.DataContext = _formular;
        _formular.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(VerbindungsFormularViewModel.Laeuft))
                VerbindenKnopf.IsEnabled = BeendenKnopf.IsEnabled = ZurueckKnopf.IsEnabled = !_formular.Laeuft;
        };

        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"));
        var skalierung = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        AppWindow.Resize(new SizeInt32((int)(BREITE * skalierung), (int)(HOEHE * skalierung)));
        Closed += Fenster_Closed;
    }

    /// <summary><c>true</c>: Die Datenbank ist erreichbar, der Start geht weiter; <c>false</c>: der Nutzer hat
    /// beendet.</summary>
    public Task<bool> ErgebnisAsync => _ergebnis.Task;

    private async void Fenster_Closed(object sender, WindowEventArgs args)
    {
        _geschlossen = true;
        if (_ergebnis.Task.IsCompleted) return;
        await _einrichtung.AbbrechenAsync();
        _ergebnis.TrySetResult(false);
    }

    private async void Einrichten_Click(object sender, RoutedEventArgs e)
    {
        if (await _einrichtung.EinrichtenAsync()) Fertig();
    }

    private async void Verbinden_Click(object sender, RoutedEventArgs e)
    {
        if (await _formular.UebernehmenAsync()) Fertig();
    }

    // Wurde das Fenster während des Wartens geschlossen, gilt das Schließen.
    private void Fertig()
    {
        if (_geschlossen) return;
        _ergebnis.TrySetResult(true);
        Close();
    }

    private void VorhandenerServer_Click(object sender, RoutedEventArgs e) => _einrichtung.VorhandenenServerWaehlen();

    private void Zurueck_Click(object sender, RoutedEventArgs e) => _einrichtung.Zurueck();

    private void Beenden_Click(object sender, RoutedEventArgs e) => Close();

    private void Anleitung_Click(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(_anleitung) { UseShellExecute = true });

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);
}
