using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Fussballturnierverwaltung.WinUi.Views;

/// <summary>Zeigt die Spielmenüs aus <see cref="SpielMenue"/> (#62, #803) an einer Zeile der Spielliste
/// (<see cref="ZeilenMenue"/>, die Liste wählt die Zeile vorher aus) und an einer Karte des Turnierbaums (angehängte
/// Eigenschaft <c>Karte</c>).</summary>
public static class SpielKontextmenue
{
    public static MenuFlyout ZeilenMenue(
        SpielplanViewModel vm, IMannschaftsAnzeige? mannschaftsZiel, SpielZeile zeile, IReadOnlyList<SpielZeile> auswahl) =>
        MenueZeichner.Menue(SpielMenue.Zeile(vm, mannschaftsZiel, zeile, auswahl, TurnierReiterAngebot.ALLE));

    /// <summary>Hängt an eine Turnierbaum-Karte (Wert: die <see cref="BracketKnotenAnzeige"/>) das Spielmenü. Ausgeführt
    /// wird es vom nächsten <see cref="ISpielAnzeige"/> im DataContext eines übergeordneten Elements. Ein Freilos hat
    /// kein Menü.</summary>
    public static readonly DependencyProperty KarteProperty = DependencyProperty.RegisterAttached(
        "Karte", typeof(object), typeof(SpielKontextmenue), new PropertyMetadata(null, KarteGeaendert));

    public static object? GetKarte(DependencyObject element) => element.GetValue(KarteProperty);

    public static void SetKarte(DependencyObject element, object? wert) => element.SetValue(KarteProperty, wert);

    private static void KarteGeaendert(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement element) return;
        element.ContextFlyout = e.NewValue is BracketKnotenAnzeige { SpielId: not null, TurnierRundeId: not null } karte
            ? MenueZeichner.Menue(SpielMenue.Karte(karte,
                () => MannschaftsKontextmenue.ZielFinden<ISpielAnzeige>(element),
                MannschaftsKontextmenue.ZielFinden<IMannschaftsAnzeige>(element), TurnierReiterAngebot.ALLE))
            : null;
    }
}
