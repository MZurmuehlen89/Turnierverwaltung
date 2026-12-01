using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Das Kontextmenü eines Spiels der Spielliste (#62, #662). Nicht passende Einträge stehen gesperrt mit
/// Begründung da („Ergebnis löschen (noch kein Ergebnis)“); gefunden wird ein Eintrag darum über seinen Anfang.</summary>
public sealed class SpielMenue(Window fenster)
{
    public const string ERGEBNIS_EINGEBEN = "Ergebnis eingeben";
    public const string ERGEBNIS_AENDERN = "Ergebnis ändern";
    public const string ERGEBNIS_LOESCHEN = "Ergebnis löschen";
    public const string SPIELVERLAUF_ANSEHEN = "Spielverlauf ansehen";

    /// <summary>Alle Einträge des offenen Menüs mit ihrem Text, wie die App ihn zeigt.</summary>
    public IReadOnlyList<string> Eintraege => [.. Alle().Select(e => e.NameOrEmpty())];

    /// <summary>Ob der Eintrag <paramref name="anfang"/> im Menü steht und aktiv ist.</summary>
    public bool IstAktiv(string anfang) => Finden(anfang) is { IsEnabled: true };

    /// <summary>Der Text des gesperrten Eintrags <paramref name="anfang"/>, null wenn er fehlt oder aktiv ist.</summary>
    public string? GesperrterText(string anfang) =>
        Finden(anfang) is { IsEnabled: false } eintrag ? eintrag.NameOrEmpty() : null;

    /// <summary>Wählt den aktiven Eintrag <paramref name="anfang"/>.</summary>
    public void Waehlen(string anfang)
    {
        var eintrag = Wait.UntilFound(() => Finden(anfang) is { IsEnabled: true } e ? e : null, Wait.DefaultTimeout,
            $"aktiver Menüeintrag „{anfang}“");
        eintrag.Activate();
    }

    /// <summary>Schließt das Menü, falls es offen ist: ein offenes Menü stört den nächsten Test.</summary>
    public void Schliessen()
    {
        if (Alle().Count == 0) return;
        FlaUI.Core.Input.Keyboard.Type(FlaUI.Core.WindowsAPI.VirtualKeyShort.ESCAPE);
        Wait.Until(() => Alle().Count == 0, Wait.DefaultTimeout, "Kontextmenü geschlossen");
    }

    private AutomationElement? Finden(string anfang) =>
        Alle().FirstOrDefault(e => e.NameOrEmpty() is var name && (name == anfang || name.StartsWith($"{anfang} (", StringComparison.Ordinal)));

    // Nur Einträge in einem Popup: die Befehlsleiste hat selbst Menüeinträge (ihre Untermenüs), auch bei geschlossenem Kontextmenü
    private List<AutomationElement> Alle() =>
    [
        .. fenster.FindAllDescendants(cf => cf.ByControlType(ControlType.Window).And(cf.ByClassName("Popup")))
            .SelectMany(popup => popup.FindAllDescendants(cf => cf.ByControlType(ControlType.MenuItem))),
    ];
}
