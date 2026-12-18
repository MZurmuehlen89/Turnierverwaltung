using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Praesentation.Anzeige;
using Microsoft.UI.Xaml.Data;

namespace Fussballturnierverwaltung.WinUi.Converters;

/// <summary>Zweite Zeile eines Eintrags in der Turnierliste, Text aus <see cref="TurnierTexte.ListenUntertitel"/>.
/// Nur lokal in TurnierlistePage registriert.</summary>
public class TurnierInstanzZuUntertitelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is TurnierInstanz instanz ? TurnierTexte.ListenUntertitel(instanz) : "";

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
