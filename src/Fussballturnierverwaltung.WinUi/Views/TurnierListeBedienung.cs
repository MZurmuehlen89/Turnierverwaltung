using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Fussballturnierverwaltung.WinUi.Views;

/// <summary>Auf- und Zuklappen der Gruppenköpfe in der ListView (#551): Klick bzw. Eingabetaste und Pfeil rechts/links.</summary>
internal static class TurnierListeBedienung
{
    public static void Klicken(TurnierGruppenliste liste, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not TurnierListenzeile { IstGruppe: true } kopf) return;
        // Erst markieren: Der Abgleich meldet die Markierung neu und spränge sonst auf die vorige Zeile zurück
        liste.MarkierteZeile = kopf;
        liste.Umschalten(kopf);
    }

    public static void Taste(TurnierGruppenliste liste, object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.Right or VirtualKey.Left)
            || (sender as ListView)?.SelectedItem is not TurnierListenzeile { IstGruppe: true } kopf) return;
        liste.Aufklappen(kopf, e.Key == VirtualKey.Right);
        e.Handled = true;
    }
}
