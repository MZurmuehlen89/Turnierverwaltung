using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace Fussballturnierverwaltung.WinUi.Converters;

/// <summary>Einzug einer Zeile der gruppierten Turnierliste (#551): 16 je Ebene.</summary>
public class EbeneZuEinzugConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => new Thickness(value is int ebene ? ebene * 16 : 0, 0, 0, 0);

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
