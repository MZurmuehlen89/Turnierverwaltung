using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Fussballturnierverwaltung.WinUi.Views;

public sealed partial class TurnierlistePage : UserControl
{
    public TurnierlistePage()
    {
        InitializeComponent();
    }

    private TurnierGruppenliste Gruppenliste => ((TurnierlisteViewModel)DataContext).TabKoordinator.Gruppenliste;

    private void Liste_ItemClick(object sender, ItemClickEventArgs e) => TurnierListeBedienung.Klicken(Gruppenliste, e);

    private void Liste_PreviewKeyDown(object sender, KeyRoutedEventArgs e) => TurnierListeBedienung.Taste(Gruppenliste, sender, e);
}
