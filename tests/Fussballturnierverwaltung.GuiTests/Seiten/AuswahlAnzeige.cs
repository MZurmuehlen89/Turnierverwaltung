using FlaUI.Core.AutomationElements;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

public static class AuswahlAnzeige
{
    /// <summary>Was die Auswahlliste <paramref name="id"/> zugeklappt anzeigt (#747, #838); leer, wenn sie nichts anzeigt.</summary>
    public static string AuswahlAnzeigeVon(this Window fenster, string id) =>
        fenster.FindById(id).AsComboBox().SelectedItem is { } eintrag ? string.Join(" | ", eintrag.DisplayedTexts()) : string.Empty;
}
