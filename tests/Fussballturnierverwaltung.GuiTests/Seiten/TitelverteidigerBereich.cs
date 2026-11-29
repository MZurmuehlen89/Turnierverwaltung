using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Bereich „Titelverteidiger und Gastgeber“ im Turnierkopf (#577): die Titelverteidiger als Mehrfachauswahl,
/// eine Zeile je Mannschaft. Zeilen werden über ihre Position (ab 0) angesprochen.</summary>
public sealed class TitelverteidigerBereich(Window fenster)
{
    private const string AUSWAHL = "Turnierkopf.TitelverteidigerAuswahl";

    public void Aufklappen()
    {
        var expander = fenster.FindById("Turnierkopf.TitelGastgeber").Patterns.ExpandCollapse.Pattern;
        if (expander.ExpandCollapseState.Value != ExpandCollapseState.Expanded)
            expander.Expand();
        Wait.Until(() => expander.ExpandCollapseState.Value == ExpandCollapseState.Expanded, Wait.DefaultTimeout,
            "Titelverteidiger und Gastgeber aufgeklappt");
    }

    public int Zeilen => fenster.FindAllById(AUSWAHL).Count;

    /// <summary>Fügt eine leere Zeile an und wählt dort <paramref name="mannschaft"/>.</summary>
    public void Hinzufuegen(string mannschaft)
    {
        int vorher = Zeilen;
        fenster.ActivateById("Turnierkopf.TitelverteidigerHinzufuegen");
        Wait.Until(() => Zeilen == vorher + 1, Wait.DefaultTimeout, "neue Titelverteidiger-Zeile");
        Auswahl(vorher).SelectItem(mannschaft);
    }

    public void Entfernen(int zeile)
    {
        int vorher = Zeilen;
        var knoepfe = fenster.FindAllById("Turnierkopf.TitelverteidigerEntfernen");
        knoepfe[zeile].AsButton().Invoke();
        Wait.Until(() => Zeilen == vorher - 1, Wait.DefaultTimeout, "Titelverteidiger-Zeile entfernt");
    }

    /// <summary>Die gewählten Mannschaften in der Reihenfolge der Zeilen.</summary>
    public IReadOnlyList<string> Gewaehlte()
    {
        Wait.Within(() => Zeilen > 0, Wait.DefaultTimeout);
        return [.. Enumerable.Range(0, Zeilen)
            .Select(z => Auswahl(z).SelectedItem?.DisplayedTexts().FirstOrDefault() ?? string.Empty)];
    }

    private ComboBox Auswahl(int zeile)
    {
        var felder = Wait.UntilFound(
            () => fenster.FindAllById(AUSWAHL) is { } gefunden && gefunden.Count > zeile ? gefunden : null,
            Wait.DefaultTimeout, $"Titelverteidiger-Zeile {zeile}");
        return felder[zeile].AsComboBox();
    }
}
