using FlaUI.Core.AutomationElements;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Seitenobjekt „Benutzer“ (#847).</summary>
public sealed class BenutzerSeite(Window fenster, Hauptfenster hauptfenster)
{
    public IReadOnlyList<string> Eintraege => [.. fenster.FindAllById("Benutzer.ListeName").Select(e => e.NameOrEmpty())];

    /// <summary>Die Turniere des gewählten Benutzers.</summary>
    public IReadOnlyList<string> Turniere => [.. fenster.FindAllById("Zuordnung.Name").Select(e => e.NameOrEmpty())];

    public string Pin => fenster.TryFindById("Benutzer.Pin")?.NameOrEmpty() ?? string.Empty;

    public bool QrCodeSichtbar => fenster.TryFindById("Benutzer.QrCode") is not null;

    public string Hinweis => fenster.TryFindById("Benutzer.Hinweis")?.NameOrEmpty() ?? string.Empty;

    public void Anlegen(string name)
    {
        fenster.ActivateById("Befehlsleiste.Neu");
        Wait.Until(() => fenster.TryFindById("Benutzer.Name") is not null, Wait.DefaultTimeout,
            "Formular für den neuen Benutzer");
        fenster.FindById("Benutzer.Name").Patterns.Value.Pattern.SetValue(name);
        fenster.ActivateById("Befehlsleiste.Speichern");
        Wait.Until(() => Eintraege.Contains(name), Wait.DefaultTimeout, "Benutzer in der Liste");
        hauptfenster.WarteBisRuhig();
    }

    public void Auswaehlen(string name)
    {
        fenster.FindAllById("Benutzer.ListeName").First(e => e.NameOrEmpty() == name).Click();
        hauptfenster.WarteBisRuhig();
    }

    public void CodeZeigen()
    {
        fenster.ActivateById("Benutzer.CodeZeigen");
        Wait.Until(() => Pin.Length > 0, Wait.DefaultTimeout, "PIN sichtbar");
    }

    /// <summary>Hakt das Turnier an, fügt es mit der vorgewählten Rolle hinzu und speichert.</summary>
    public void ZuTurnierHinzufuegen(string turnier)
    {
        fenster.FindAllById("Zuordnung.Kandidat").First(e => e.NameOrEmpty().StartsWith(turnier)).AsCheckBox().IsChecked = true;
        fenster.ActivateById("Zuordnung.Hinzufuegen");
        Wait.Until(() => Turniere.Any(t => t.StartsWith(turnier)), Wait.DefaultTimeout, "Turnier beim Benutzer");
        fenster.ActivateById("Befehlsleiste.Speichern");
        hauptfenster.WarteBisRuhig();
    }

    /// <summary>Deaktiviert den gewählten Benutzer, bestätigt die Rückfrage und wartet, bis er aus den Aktiven fehlt.</summary>
    public void Deaktivieren(string name)
    {
        fenster.ActivateById("Befehlsleiste.BenutzerDeaktivieren");
        Dialog.WaitFor(fenster, "Benutzer deaktivieren").Confirm();
        Wait.Until(() => !Eintraege.Contains(name), Wait.DefaultTimeout, "Benutzer nicht mehr unter den Aktiven");
    }
}
