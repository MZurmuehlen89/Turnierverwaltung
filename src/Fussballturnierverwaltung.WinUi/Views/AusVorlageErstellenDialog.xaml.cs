using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace Fussballturnierverwaltung.WinUi.Views;

public sealed partial class AusVorlageErstellenDialog : ContentDialog
{
    public AusVorlageErstellenViewModel ViewModel { get; }

    public AusVorlageErstellenDialog(AusVorlageErstellenViewModel viewModel)
    {
        InitializeComponent();
        ViewModel = viewModel;
        DataContext = ViewModel;
        Loaded += async (_, _) => await ViewModel.LadenAsync();
    }

    // Dialog bleibt bei Fehlern offen (z.B. Validierungsfehler aus
    // TurnierKlonService), daher Deferral statt einfachem Command-Binding auf den Primary-Button.
    private async void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            await ViewModel.ErstellenAsync();
            if (ViewModel.ErstellteInstanz is null)
                args.Cancel = true;
        }
        finally
        {
            deferral.Complete();
        }
    }
}
