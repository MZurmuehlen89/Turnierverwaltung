using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.UI.Xaml.Controls;
using Fussballturnierverwaltung.WinUi.Ribbon;
using MenueSymbol = Fussballturnierverwaltung.Praesentation.Ribbon.Symbol;

namespace Fussballturnierverwaltung.WinUi.Views;

/// <summary>Zeichnet die Einträge aus <see cref="SpielMenue"/> als <see cref="MenuFlyout"/> (#803).</summary>
internal static class MenueZeichner
{
    public static MenuFlyout Menue(IReadOnlyList<MenueEintrag> eintraege)
    {
        var menue = new MenuFlyout();
        foreach (var eintrag in eintraege) menue.Items.Add(Element(eintrag));
        return menue;
    }

    private static MenuFlyoutItemBase Element(MenueEintrag eintrag)
    {
        if (eintrag.IstTrenner) return new MenuFlyoutSeparator();
        if (eintrag.Unterpunkte.Count > 0)
        {
            var untermenue = new MenuFlyoutSubItem { Text = eintrag.Text };
            foreach (var unterpunkt in eintrag.Unterpunkte) untermenue.Items.Add(Element(unterpunkt));
            return untermenue;
        }

        var element = new MenuFlyoutItem { Text = eintrag.Beschriftung, Icon = Icon(eintrag.Symbol) };
        element.Click += (_, _) => Ablaufprotokoll.Bedienung(eintrag.Text);
        if (eintrag.SperrGrund is null) element.Command = eintrag.Befehl;
        else element.IsEnabled = false;
        return element;
    }

    // Die Menüs nutzen eigene Symbole, nicht die Glyphen der Befehlsleiste (z. B. Video statt Lupe).
    private static IconElement? Icon(MenueSymbol? symbol) => symbol switch
    {
        MenueSymbol.Bearbeiten => new SymbolIcon(Symbol.Edit),
        MenueSymbol.Starten => new SymbolIcon(Symbol.Play),
        MenueSymbol.Ausfuehrlich => new SymbolIcon(Symbol.Video),
        MenueSymbol.Verlauf => new SymbolIcon(Symbol.Clock),
        MenueSymbol.Loeschen => new SymbolIcon(Symbol.Delete),
        MenueSymbol.Liste => new SymbolIcon(Symbol.List),
        MenueSymbol.Statistik => new FontIcon { Glyph = SymbolGlyphen.Glyphe(MenueSymbol.Statistik) },
        _ => null,
    };
}
