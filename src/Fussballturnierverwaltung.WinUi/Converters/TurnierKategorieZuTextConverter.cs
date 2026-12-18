using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Anzeige;
using Microsoft.UI.Xaml.Data;

namespace Fussballturnierverwaltung.WinUi.Converters;

/// <summary>Nur lokal in TurnierkopfPage registriert — kein globaler App.xaml-Eintrag, analog
/// VerfahrenArtZuTextConverter.</summary>
public class TurnierKategorieZuTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is TurnierKategorie k ? TurnierTexte.Kategorie(k) : value?.ToString() ?? "";

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
