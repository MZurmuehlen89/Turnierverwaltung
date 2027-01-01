using FlaUI.Core.AutomationElements;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Seitenobjekt „Turniere“: links die Turnierliste, rechts die Reiter Turnierkopf, Runden, Vorbelegung und Turnierteam.
/// Die Befehlsleiste gehört immer dem gewählten Reiter, darum wählt jeder Zugriff zuerst seinen Reiter.</summary>
public sealed class TurnierlisteSeite(Window fenster, Hauptfenster hauptfenster)
{
    private const string DIALOGTITEL = "Aus Vorlage erstellen";

    /// <summary>Der Reiter „Turnierkopf“ samt Liste: Neu, Speichern, Abbrechen und Löschen eines Turniers.</summary>
    public StammdatenEditor Kopf() => Reiter("Turnierkopf",
        () => new StammdatenEditor(fenster, hauptfenster, "Turnierkopf", "Turnier löschen", listenPraefix: "Turniere"));

    public TurnierListe Liste()
    {
        Kopf();
        return new TurnierListe(fenster);
    }

    /// <summary>Der Bereich „Quoten“ des Turnierkopfs (#572).</summary>
    public QuotenBereich Quoten()
    {
        Kopf();
        return new QuotenBereich(fenster);
    }

    /// <summary>Der Bereich „Titelverteidiger und Gastgeber“ des Turnierkopfs (#577).</summary>
    public TitelverteidigerBereich Titelverteidiger()
    {
        Kopf();
        return new TitelverteidigerBereich(fenster);
    }

    public RundenReiter Runden() => Reiter("Runden", () => new RundenReiter(fenster, hauptfenster));

    public VorbelegungReiter Vorbelegung() => Reiter("Vorbelegung", () => new VorbelegungReiter(fenster, hauptfenster));

    /// <summary>Die Mitglieder im Reiter „Turnierteam“ des gewählten Turniers (#847).</summary>
    public IReadOnlyList<string> Turnierteam() => Reiter("Turnierteam",
        () => (IReadOnlyList<string>)[.. fenster.FindAllById("Zuordnung.Name").Select(e => e.NameOrEmpty())]);

    /// <summary>Die Meldungen der Live-Prüfung im Turnierkopf, sobald sie <paramref name="erwartet"/> entsprechen
    /// (Reihenfolge egal) – sonst die tatsächlichen.</summary>
    public IReadOnlyList<string> KopfFehlerAbwarten(params string[] erwartet) => Wait.UntilExpected(
        () => KopfFehler, ist => ist.Order().SequenceEqual(erwartet.Order()), Wait.DefaultTimeout);

    private IReadOnlyList<string> KopfFehler => new MeldungsLeiste(fenster, "Turnierkopf").Fehler;

    /// <summary>Legt im Turnierkopf ein Turnier ohne Vorlage an. Danach ist es in der Liste gewählt. Das
    /// Standard-Regelwerk gilt für alle Runden ohne eigenes; ohne Regelwerk lässt sich keine Runde spielen.</summary>
    public void Anlegen(string name, string saison, int mannschaften, string standardRegelwerk)
    {
        var kopf = Kopf();
        kopf.Neu();
        kopf.WertSetzen("Name", name);
        kopf.WertSetzen("Saison", saison);
        kopf.WertSetzen("Mannschaftsanzahl", mannschaften.ToString());
        kopf.Auswahl("StandardRegelwerk", standardRegelwerk);
        kopf.Speichern();
        // Eine offene Rückfrage (#820: ungespeicherte Runden des vorigen Turniers) hält das Speichern auf
        Wait.Until(() => hauptfenster.OffeneDialoge.Count == 0 && kopf.Wert("Name") == name && fenster.FindByName("Runden", FlaUI.Core.Definitions.ControlType.TabItem).IsEnabled,
            Wait.DefaultTimeout, $"'{name}' gespeichert und gewählt, keine Rückfrage offen");
    }

    /// <summary>Legt über den Dialog „Aus Vorlage erstellen“ ein echtes Turnier an. Die Vorlage wird über Name und
    /// Variante bestimmt, weil mehrere Vorlagen gleich heißen („Mini-Turnier“ mit 4 und 8 Teams). Der Name kommt
    /// nach der Saison, weil die Saison den vorgeschlagenen Namen überschreibt.</summary>
    public void AusVorlageErstellen(string vorlage, string variante, string saison, string name)
    {
        Kopf();
        fenster.ActivateById("Befehlsleiste.AusVorlageErstellen");
        var dialog = Dialog.WaitFor(fenster, DIALOGTITEL);
        dialog.Element.FindById("AusVorlage.Vorlage").AsComboBox().SelectItem(vorlage, variante);
        dialog.Element.FindById("AusVorlage.Saison").Patterns.Value.Pattern.SetValue(saison);
        dialog.Element.FindById("AusVorlage.Name").Patterns.Value.Pattern.SetValue(name);
        dialog.Confirm();

        Wait.Until(() => Dialog.FindOpen(fenster).All(d => d.Title != DIALOGTITEL), Wait.DefaultTimeout,
            $"Dialog '{DIALOGTITEL}' geschlossen");
        hauptfenster.WarteBisRuhig();
    }

    private T Reiter<T>(string kopf, Func<T> erzeugen)
    {
        fenster.SelectTab(kopf);
        hauptfenster.WarteBisRuhig();
        return erzeugen();
    }
}
