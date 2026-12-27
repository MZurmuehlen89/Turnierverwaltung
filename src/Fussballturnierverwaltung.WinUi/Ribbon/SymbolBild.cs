using Fussballturnierverwaltung.Praesentation.Ribbon;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Symbol = Fussballturnierverwaltung.Praesentation.Ribbon.Symbol;

namespace Fussballturnierverwaltung.WinUi.Ribbon;

/// <summary>Das Bild zu einem <see cref="Symbol"/>: eine Glyphe oder, wo die Schrift keine hat, der gezeichnete Pfad.</summary>
public static class SymbolBild
{
    public static IconElement Erzeugen(Symbol symbol) => SymbolGlyphen.Pfad(symbol) is { } pfad
        // „F1“ füllt wie SVG (nonzero); ohne die Angabe füllt XAML abwechselnd
        ? new PathIcon { Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), "F1 " + pfad) }
        : new FontIcon { Glyph = SymbolGlyphen.Glyphe(symbol) };
}
