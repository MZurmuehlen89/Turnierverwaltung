using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using System.Collections.Specialized;

namespace Fussballturnierverwaltung.WinUi.Views;

/// <summary>Ein Schuss im Elfmeterschießen für die Punktreihe des <see cref="SpielZeitstrahlControl"/>.</summary>
public sealed record ElfmeterPunkt(bool IstTreffer)
{
    public Visibility Treffer    => IstTreffer ? Visibility.Visible : Visibility.Collapsed;
    public Visibility Fehlschuss => IstTreffer ? Visibility.Collapsed : Visibility.Visible;
}

/// <summary>Issue #341 Teil B: kompakter horizontaler Zeitstrahl über die Spieldauer. Liest dieselben
/// <see cref="EinzelspielEreignisZeile"/>n wie die vertikale Zeitleiste (siehe
/// <see cref="Zeitleiste.Erstellen"/>) und ergänzt sie als Überblick. Was er zeigt, bestimmt
/// <see cref="ZeitstrahlBild"/> (#805); hier wird nur gezeichnet.</summary>
public sealed partial class SpielZeitstrahlControl : UserControl
{
    private const double MARKER_GROESSE = 16;

    public static readonly DependencyProperty EreignisseProperty = DependencyProperty.Register(
        nameof(Ereignisse), typeof(object), typeof(SpielZeitstrahlControl),
        new PropertyMetadata(null, (d, e) => ((SpielZeitstrahlControl)d).QuelleGewechselt(e.OldValue, e.NewValue)));

    public static readonly DependencyProperty IconVorlageProperty = DependencyProperty.Register(
        nameof(IconVorlage), typeof(DataTemplate), typeof(SpielZeitstrahlControl),
        new PropertyMetadata(null, (d, _) => ((SpielZeitstrahlControl)d).NeuzeichnenAnfordern()));

    public static readonly DependencyProperty HeimKuerzelProperty = DependencyProperty.Register(
        nameof(HeimKuerzel), typeof(string), typeof(SpielZeitstrahlControl),
        new PropertyMetadata(null, (d, _) => ((SpielZeitstrahlControl)d).NeuzeichnenAnfordern()));

    public static readonly DependencyProperty AuswaertsKuerzelProperty = DependencyProperty.Register(
        nameof(AuswaertsKuerzel), typeof(string), typeof(SpielZeitstrahlControl),
        new PropertyMetadata(null, (d, _) => ((SpielZeitstrahlControl)d).NeuzeichnenAnfordern()));

    /// <summary>Kürzel des Teams, dessen Ereignisse oberhalb des Balkens stehen.</summary>
    public string? HeimKuerzel
    {
        get => (string?)GetValue(HeimKuerzelProperty);
        set => SetValue(HeimKuerzelProperty, value);
    }

    /// <summary>Kürzel des Teams, dessen Ereignisse unterhalb des Balkens stehen.</summary>
    public string? AuswaertsKuerzel
    {
        get => (string?)GetValue(AuswaertsKuerzelProperty);
        set => SetValue(AuswaertsKuerzelProperty, value);
    }

    /// <summary>Collection von <see cref="EinzelspielEreignisZeile"/> (typisch eine ObservableCollection
    /// aus dem ViewModel) — als object deklariert, damit die WinRT-Bindung ohne generische Typprüfung greift.</summary>
    public object? Ereignisse
    {
        get => GetValue(EreignisseProperty);
        set => SetValue(EreignisseProperty, value);
    }

    /// <summary>Icon-Vorlage des Aufrufers (EreignisIconVorlage/MiniEreignisIconVorlage), damit die Marker
    /// exakt den Icons der vertikalen Zeitleiste daneben entsprechen.</summary>
    public DataTemplate? IconVorlage
    {
        get => (DataTemplate?)GetValue(IconVorlageProperty);
        set => SetValue(IconVorlageProperty, value);
    }

    private bool _neuzeichnenAngefordert;

    public SpielZeitstrahlControl()
    {
        InitializeComponent();
        Loaded   += (_, _) => { Abonnieren(Ereignisse); NeuzeichnenAnfordern(); };
        Unloaded += (_, _) => Abbestellen(Ereignisse);
    }

    private void QuelleGewechselt(object? alt, object? neu)
    {
        Abbestellen(alt);
        if (IsLoaded) Abonnieren(neu);
        NeuzeichnenAnfordern();
    }

    private void Abonnieren(object? quelle)
    {
        if (quelle is INotifyCollectionChanged ncc)
        {
            ncc.CollectionChanged -= Quelle_CollectionChanged;
            ncc.CollectionChanged += Quelle_CollectionChanged;
        }
    }

    private void Abbestellen(object? quelle)
    {
        if (quelle is INotifyCollectionChanged ncc)
            ncc.CollectionChanged -= Quelle_CollectionChanged;
    }

    private void Quelle_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => NeuzeichnenAnfordern();

    private void Zeichenflaeche_SizeChanged(object sender, SizeChangedEventArgs e) => Neuzeichnen();

    // Die ViewModels füllen die Collection zeilenweise (Clear + viele Add) — ein Neuaufbau pro Änderung
    // wäre Verschwendung, daher auf einen Dispatcher-Tick bündeln.
    private void NeuzeichnenAnfordern()
    {
        if (_neuzeichnenAngefordert) return;
        _neuzeichnenAngefordert = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            _neuzeichnenAngefordert = false;
            Neuzeichnen();
        });
    }

    private void Neuzeichnen()
    {
        var bild = ZeitstrahlBild.Aus(Ereignisse as IEnumerable<EinzelspielEreignisZeile> ?? []);

        KuerzelAnzeigen();

        double breite = Zeichenflaeche.ActualWidth;
        var layout = new ZeitstrahlLayout(breite, bild.MitVerlaengerung);

        SegmenteSetzen(layout);
        MarkerFlaeche.Children.Clear();
        if (breite > 0) MarkerZeichnen(bild, layout);
        ElfmeterAnzeigen(bild);
    }

    private void KuerzelAnzeigen()
    {
        HeimKuerzelText.Text      = HeimKuerzel ?? "";
        AuswaertsKuerzelText.Text = AuswaertsKuerzel ?? "";
        KuerzelSpalte.Visibility  = string.IsNullOrEmpty(HeimKuerzel) && string.IsNullOrEmpty(AuswaertsKuerzel)
            ? Visibility.Collapsed : Visibility.Visible;
    }

    // Segment-Spalten: Segment, Lücke, Segment, … — nicht benötigte Verlängerungsspalten auf 0
    private void SegmenteSetzen(ZeitstrahlLayout layout)
    {
        var spalten = SegmentLeiste.ColumnDefinitions;
        for (int i = 0; i < spalten.Count; i++)
            spalten[i].Width = new GridLength(layout.SpaltenBreite(i));
    }

    private void MarkerZeichnen(ZeitstrahlBild bild, ZeitstrahlLayout layout)
    {
        double auswaertsTop = Zeichenflaeche.Height - MARKER_GROESSE;
        foreach (var eintrag in bild.Marker)
        {
            var marker = MarkerErzeugen(eintrag);
            Canvas.SetLeft(marker, layout.XFuerMinute(eintrag.Zeile.MinuteWert) - MARKER_GROESSE / 2);
            Canvas.SetTop(marker, eintrag.Zeile.IstHeimSeite ? 0 : auswaertsTop);
            MarkerFlaeche.Children.Add(marker);
        }
    }

    private ZeitstrahlMarker MarkerErzeugen(ZeitstrahlEintrag eintrag)
    {
        var zeile = eintrag.Zeile;
        var marker = new ZeitstrahlMarker
        {
            Content = zeile,
            ContentTemplate = IconVorlage,
            Width = MARKER_GROESSE,
            Height = MARKER_GROESSE,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        ToolTipService.SetToolTip(marker, eintrag.Beschreibung);
        AutomationProperties.SetAutomationId(marker, zeile.IstHeimSeite ? "Zeitstrahl.HeimMarker" : "Zeitstrahl.AuswaertsMarker");
        AutomationProperties.SetName(marker, zeile.Art);
        AutomationProperties.SetHelpText(marker, eintrag.Beschreibung);
        return marker;
    }

    private void ElfmeterAnzeigen(ZeitstrahlBild bild)
    {
        HeimElfmeter.ItemsSource      = bild.HeimElfmeter.Select(treffer => new ElfmeterPunkt(treffer)).ToList();
        AuswaertsElfmeter.ItemsSource = bild.AuswaertsElfmeter.Select(treffer => new ElfmeterPunkt(treffer)).ToList();
        ElfmeterBereich.Visibility    = bild.HatElfmeter ? Visibility.Visible : Visibility.Collapsed;
    }
}

/// <summary>Marker eines Ereignisses auf dem Zeitstrahl. Ein <see cref="ContentPresenter"/> hat keinen eigenen
/// Automation-Peer und fehlt damit im UIA-Baum — der GUI-Test zählt die Marker je Seite (#534).</summary>
public sealed partial class ZeitstrahlMarker : ContentPresenter
{
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}
