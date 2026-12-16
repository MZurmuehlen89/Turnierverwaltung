using Fussballturnierverwaltung.Praesentation.Anzeige;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace Fussballturnierverwaltung.WinUi.Views;

/// <summary>
/// Spielfeld-Symbol der Spielweise (#667): ein kleines Spielfeld (64 × 24, eigenes Tor links) mit dem
/// Mannschaftsblock, im Code gezeichnet. Die beiden Farben kommen per <c>{ThemeResource}</c> aus dem XAML, der Zustand
/// aus <see cref="IstGewaehlt"/>: Die geerbte Vordergrundfarbe des Knopfs kommt bei einem eigenen Control nicht an –
/// das Symbol blieb in der Farbe stehen, die es beim Laden hatte (im Hellmodus schwarz, im Dunkelmodus weiß, auch auf
/// der Akzentfläche; Nutzerbefund in #667).
/// </summary>
public sealed class SpielfeldSymbol : UserControl
{
    private readonly Canvas _flaeche = new() { Width = SpielfeldSymbolGeometrie.BREITE, Height = SpielfeldSymbolGeometrie.HOEHE };

    public static readonly DependencyProperty DarstellungProperty = DependencyProperty.Register(
        nameof(Darstellung), typeof(SpielfeldDarstellung), typeof(SpielfeldSymbol),
        new PropertyMetadata(SpielfeldDarstellung.Grundausrichtung, (d, _) => ((SpielfeldSymbol)d).Zeichnen()));

    public static readonly DependencyProperty StufeProperty = DependencyProperty.Register(
        nameof(Stufe), typeof(int), typeof(SpielfeldSymbol), new PropertyMetadata(0, (d, _) => ((SpielfeldSymbol)d).Zeichnen()));

    public static readonly DependencyProperty FarbeProperty = DependencyProperty.Register(
        nameof(Farbe), typeof(Brush), typeof(SpielfeldSymbol), new PropertyMetadata(null, (d, _) => ((SpielfeldSymbol)d).Zeichnen()));

    public static readonly DependencyProperty GewaehltFarbeProperty = DependencyProperty.Register(
        nameof(GewaehltFarbe), typeof(Brush), typeof(SpielfeldSymbol), new PropertyMetadata(null, (d, _) => ((SpielfeldSymbol)d).Zeichnen()));

    public static readonly DependencyProperty IstGewaehltProperty = DependencyProperty.Register(
        nameof(IstGewaehlt), typeof(bool), typeof(SpielfeldSymbol), new PropertyMetadata(false, (d, _) => ((SpielfeldSymbol)d).Zeichnen()));

    /// <summary>Farbe auf dem nicht gewählten Knopf.</summary>
    public Brush? Farbe
    {
        get => (Brush?)GetValue(FarbeProperty);
        set => SetValue(FarbeProperty, value);
    }

    /// <summary>Farbe auf der Akzentfläche des gewählten Knopfs.</summary>
    public Brush? GewaehltFarbe
    {
        get => (Brush?)GetValue(GewaehltFarbeProperty);
        set => SetValue(GewaehltFarbeProperty, value);
    }

    public bool IstGewaehlt
    {
        get => (bool)GetValue(IstGewaehltProperty);
        set => SetValue(IstGewaehltProperty, value);
    }

    public SpielfeldDarstellung Darstellung
    {
        get => (SpielfeldDarstellung)GetValue(DarstellungProperty);
        set => SetValue(DarstellungProperty, value);
    }

    public int Stufe
    {
        get => (int)GetValue(StufeProperty);
        set => SetValue(StufeProperty, value);
    }

    public SpielfeldSymbol()
    {
        Content = _flaeche;
        IsTabStop = false;
        Loaded += (_, _) => Zeichnen();
    }

    private void Zeichnen()
    {
        _flaeche.Children.Clear();
        if ((IstGewaehlt ? GewaehltFarbe : Farbe) is not { } farbe) return;

        foreach (var form in SpielfeldSymbolGeometrie.Formen(Darstellung, Stufe))
        {
            switch (form)
            {
                case SpielfeldRechteck r:
                    Hinzu(RechteckErzeugen(r, farbe), r.X, r.Y);
                    break;
                case SpielfeldLinienzug l:
                    Hinzu(LinienzugErzeugen(l, farbe), 0, 0);
                    break;
            }
        }
    }

    private static Rectangle RechteckErzeugen(SpielfeldRechteck r, Brush farbe)
    {
        var rechteck = new Rectangle
        {
            Width = r.Breite, Height = r.Hoehe, RadiusX = r.Radius, RadiusY = r.Radius, Opacity = r.Deckkraft
        };
        if (r.Gefuellt) rechteck.Fill = farbe;
        else
        {
            rechteck.Stroke = farbe;
            rechteck.StrokeThickness = 1;
        }
        return rechteck;
    }

    private static Polyline LinienzugErzeugen(SpielfeldLinienzug l, Brush farbe)
    {
        var linie = new Polyline { Stroke = farbe, StrokeThickness = l.Strichstaerke, Opacity = l.Deckkraft };
        foreach (var punkt in l.Punkte) linie.Points.Add(new Point(punkt.X, punkt.Y));
        return linie;
    }

    private void Hinzu(UIElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        _flaeche.Children.Add(element);
    }
}
