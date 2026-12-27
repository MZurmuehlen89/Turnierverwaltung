using FlaUI.Core.AutomationElements;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Seitenobjekt „Helfer-Zugänge“ (#658).</summary>
public sealed class HelferZugaengeSeite(Window fenster, Hauptfenster hauptfenster)
{
    public IReadOnlyList<string> Eintraege =>
        [.. fenster.FindAllById("HelferZugaenge.ListeName").Select(e => e.NameOrEmpty())];

    public string Pin => fenster.TryFindById("HelferZugaenge.Pin")?.NameOrEmpty() ?? string.Empty;

    public bool QrCodeSichtbar => fenster.TryFindById("HelferZugaenge.QrCode") is not null;

    public string Hinweis => fenster.TryFindById("HelferZugaenge.Hinweis")?.NameOrEmpty() ?? string.Empty;

    public void TurnierWaehlen(string turnier)
    {
        fenster.FindById("HelferZugaenge.Turnier").AsComboBox().SelectItem(turnier);
        hauptfenster.WarteBisRuhig();
    }

    public void Anlegen(string bezeichnung)
    {
        fenster.ActivateById("Befehlsleiste.Neu");
        Wait.Until(() => fenster.TryFindById("HelferZugaenge.Bezeichnung") is not null, Wait.DefaultTimeout,
            "Formular für den neuen Zugang");
        fenster.FindById("HelferZugaenge.Bezeichnung").Patterns.Value.Pattern.SetValue(bezeichnung);
        fenster.ActivateById("Befehlsleiste.Speichern");
        Wait.Until(() => Eintraege.Contains(bezeichnung), Wait.DefaultTimeout, "Zugang in der Liste");
        hauptfenster.WarteBisRuhig();
    }

    public void CodeZeigen()
    {
        fenster.ActivateById("HelferZugaenge.CodeZeigen");
        Wait.Until(() => Pin.Length > 0, Wait.DefaultTimeout, "PIN sichtbar");
    }

    /// <summary>Sperrt den gewählten Zugang, bestätigt die Rückfrage und wartet, bis der Knopf „Entsperren“ heißt.</summary>
    public void Sperren()
    {
        fenster.ActivateById("Befehlsleiste.ZugangSperren");
        Dialog.WaitFor(fenster, "Zugang sperren").Confirm();
        Wait.Until(() => fenster.TryFindById("Befehlsleiste.ZugangSperren")?.NameOrEmpty() == "Entsperren",
            Wait.DefaultTimeout, "Zugang gesperrt");
    }
}
