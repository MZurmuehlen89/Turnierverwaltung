using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace Fussballturnierverwaltung.WinUi.Converters;

/// <summary>Abstand oberhalb einer Spielzeile (#610, #340): die erste Zeile einer Hin-/Rückspiel-Paarung nach der
/// ersten bekommt 10 Pixel, alle anderen keinen.</summary>
public class PaarungsAbstandConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? new Thickness(0, 10, 0, 0) : new Thickness(0);

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
