using Microsoft.UI.Text;
using Microsoft.UI.Xaml.Data;

namespace Fussballturnierverwaltung.WinUi.Converters;

/// <summary>Fettschrift für einen Wahrheitswert (#610): ViewModels melden „Sieger“/„hervorgehoben“, die Schriftstärke
/// bestimmt erst die Oberfläche.</summary>
public class FettWennWahrConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? FontWeights.Bold : FontWeights.Normal;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
