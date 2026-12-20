using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Anzeige;
using Microsoft.UI.Xaml.Data;

namespace Fussballturnierverwaltung.WinUi.Converters;

/// <summary>Nur lokal in Views registriert, die Rundenart anzeigen (aktuell nur RundenPage) — kein
/// globaler App.xaml-Eintrag, analog zu VerfahrenArtZuTextConverter.</summary>
public class RundenartZuTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is Rundenart r ? RundenTexte.Rundenart(r) : value?.ToString() ?? "";

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
