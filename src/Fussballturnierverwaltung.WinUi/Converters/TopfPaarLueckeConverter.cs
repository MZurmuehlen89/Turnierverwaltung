using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace Fussballturnierverwaltung.WinUi.Converters;

/// <summary>Rechter Rand einer Zelle oder Spalte der Gegner-Matrix (#610, #469): 14 Pixel Lücke nach jedem
/// Topf-Paar, sonst 2.</summary>
public class TopfPaarLueckeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => new Thickness(0, 0, value is true ? 14 : 2, 0);

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
