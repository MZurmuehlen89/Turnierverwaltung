using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using System.ComponentModel;

namespace Fussballturnierverwaltung.WinUi.Views;

/// <summary>Die Konfliktmeldung mit ihren Knöpfen (#656). Kennungen für GUI-Tests: <c>&lt;Präfix&gt;.KonfliktText</c>,
/// <c>.KonfliktNeuLaden</c>, <c>.KonfliktTrotzdem</c> wie im Web.</summary>
public sealed partial class KonfliktMeldung : UserControl
{
    /// <summary>Beide Knöpfe (rund 240) und daneben noch 260 für den Text, wie im Web.</summary>
    private const double SCHMAL_UNTER = 540;

    private KonfliktViewModel? _konflikt;

    public KonfliktMeldung()
    {
        InitializeComponent();
        DataContextChanged += (_, e) => Beobachten(e.NewValue as KonfliktViewModel);
        Loaded += (_, _) => Beobachten(DataContext as KonfliktViewModel);
        Unloaded += (_, _) => Beobachten(null);
        SizeChanged += (_, e) => VisualStateManager.GoToState(this, e.NewSize.Width < SCHMAL_UNTER ? "Schmal" : "Breit", false);
    }

    public string AutomationPraefix
    {
        get;
        set
        {
            field = value;
            AutomationProperties.SetAutomationId(Meldungstext, $"{value}.KonfliktText");
            AutomationProperties.SetAutomationId(NeuLaden, $"{value}.KonfliktNeuLaden");
            AutomationProperties.SetAutomationId(Trotzdem, $"{value}.KonfliktTrotzdem");
        }
    } = "";

    private void Beobachten(KonfliktViewModel? neu)
    {
        if (_konflikt is not null) _konflikt.PropertyChanged -= KonfliktGeaendert;
        _konflikt = neu;
        if (_konflikt is not null) _konflikt.PropertyChanged += KonfliktGeaendert;
    }

    // LiveSetting allein sagt der Sprachausgabe nichts: WinUI meldet eine Textänderung nicht von selbst.
    private void KonfliktGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(KonfliktViewModel.Text) || _konflikt?.IstOffen != true) return;
        DispatcherQueue.TryEnqueue(() =>
            FrameworkElementAutomationPeer.FromElement(Meldungstext)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged));
    }
}
