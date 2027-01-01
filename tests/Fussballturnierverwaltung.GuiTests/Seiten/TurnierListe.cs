using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Die gruppierte Liste der Seite „Turniere“ (#551). Gelesen werden nur die gebauten Zeilen von oben.</summary>
public sealed class TurnierListe(Window fenster)
{
    /// <summary>Gruppen- und Turniernamen in Anzeigereihenfolge.</summary>
    public IReadOnlyList<string> Titel => [.. Zeilen().Select(TitelVon)];

    public void VorlagenAnzeigen() => fenster.FindById("Turniere.NurVorlagen").Patterns.Toggle.Pattern.Toggle();

    /// <summary>Mausklick, auch auf einen Gruppenkopf: Nur er löst das Auf- und Zuklappen aus.</summary>
    public void Anklicken(string titel) => Zeile(titel).Click();

    /// <summary>Wählt die erste Zeile unter dem Gruppenkopf <paramref name="titel"/>.</summary>
    public void ErsteUnterAnklicken(string titel) => Wait.UntilFound(
        () => Zeilen().SkipWhile(z => TitelVon(z) != titel).Skip(1).FirstOrDefault(), Wait.DefaultTimeout, $"Zeile unter '{titel}'").Click();

    public bool Abwarten(string titel, bool vorhanden) => Wait.Within(() => Titel.Contains(titel) == vorhanden, Wait.DefaultTimeout);

    private AutomationElement Zeile(string titel) => Wait.UntilFound(
        () => Zeilen().FirstOrDefault(z => TitelVon(z) == titel), Wait.DefaultTimeout, $"'{titel}' in der Turnierliste");

    private AutomationElement[] Zeilen() => fenster.FindById("Turniere.Liste")
        .FindAllDescendants(cf => cf.ByControlType(ControlType.ListItem));

    private static string TitelVon(AutomationElement zeile) =>
        zeile.TextOf("Turniere.ListeGruppe") is { Length: > 0 } gruppe ? gruppe : zeile.TextOf("Turniere.ListeName");
}
