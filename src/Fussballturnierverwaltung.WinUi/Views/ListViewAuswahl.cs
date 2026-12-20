using Fussballturnierverwaltung.Praesentation.Helpers;
using Microsoft.UI.Xaml.Controls;

namespace Fussballturnierverwaltung.WinUi.Views;

/// <summary>Worauf ein Rechtsklick in einer ListView mit Mehrfachauswahl wirkt.</summary>
internal static class ListViewAuswahl
{
    /// <summary>Siehe <see cref="MarkierAuswahl.Ziel{T}"/>.</summary>
    public static List<T> Ziel<T>(ListView liste, T rechtsgeklickt) where T : notnull =>
        MarkierAuswahl.Ziel((T[])[.. liste.SelectedItems.OfType<T>()], rechtsgeklickt);
}
