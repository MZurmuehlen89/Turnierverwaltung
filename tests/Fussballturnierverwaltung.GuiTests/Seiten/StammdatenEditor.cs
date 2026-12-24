using FlaUI.Core.AutomationElements;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Was alle Stammdaten-Editoren gemeinsam haben (#530): links eine Liste mit Suchfeld, rechts das Formular,
/// darüber die Befehlsleiste mit Neu, Speichern, Abbrechen und Löschen. Die AutomationIds folgen dem Schema
/// <c>&lt;Präfix&gt;.Suche</c>, <c>.Liste</c>, <c>.ListeName</c>, <c>.Name</c> und die <see cref="MeldungsLeiste"/>. Die Listen
/// zeigen auch alle Einträge des Seeds, darum filtert jeder Zugriff erst per Suchfeld auf den eindeutigen Testnamen.
/// <paramref name="listenPraefix"/> gilt für Suchfeld und Liste, wenn sie zu einer anderen View gehören als das
/// Formular (Turniere: Liste in der Turnierliste, Formular im Turnierkopf).</summary>
public sealed class StammdatenEditor(
    Window fenster, Hauptfenster hauptfenster, string praefix, string loeschdialog, string? listenPraefix = null)
{
    private readonly string _listenPraefix = listenPraefix ?? praefix;

    public bool SpeichernFreigegeben => fenster.FindById("Befehlsleiste.Speichern").IsEnabled;

    /// <summary>Die Speichermeldung in der Meldungsleiste; leer, solange keine angezeigt wird.</summary>
    public string Fehlermeldung => new MeldungsLeiste(fenster, praefix).Fehlermeldung;

    public void Neu() => fenster.ActivateById("Befehlsleiste.Neu");

    /// <summary>Das Formularfeld <c>&lt;Präfix&gt;.&lt;feld&gt;</c>, etwa für <see cref="Feldmarkierung"/>.</summary>
    public AutomationElement Feld(string feld) => fenster.FindById($"{praefix}.{feld}");

    /// <summary>Die Meldungsleiste des Formulars.</summary>
    public MeldungsLeiste Meldungen => new(fenster, praefix);

    public void Abbrechen() => fenster.ActivateById("Befehlsleiste.Abbrechen");

    /// <summary>Speichert und wartet, bis die Seite neu geladen hat. Der gesperrte Speichern-Knopf zeigt nur, dass der
    /// Klick angekommen ist – der Befehl ist auch während der Ausführung gesperrt; das Ende meldet der Ladezustand,
    /// weil der Editor als Vorgang speichert (#597). Lehnt die App das Speichern ab, scheitert der Aufruf mit
    /// ihrer Meldung (#703).</summary>
    public void Speichern()
    {
        fenster.ActivateById("Befehlsleiste.Speichern");
        var meldungen = Meldungen;
        // Scheitert das Speichern schnell, ist der Knopf schon wieder freigegeben – dann steht die Meldung da
        Wait.Until(() => !SpeichernFreigegeben || meldungen.Speicherfehler.Length > 0, Wait.DefaultTimeout,
            "Speichern gestartet (Knopf gesperrt)");
        hauptfenster.WarteBisRuhig();
        meldungen.SpeicherfehlerMelden();
    }

    /// <summary>Ob Speichern freigegeben ist, sobald es <paramref name="erwartet"/> ist – die Live-Prüfung sperrt es
    /// bei Fehlern (#602).</summary>
    public bool SpeichernFreigabeAbwarten(bool erwartet)
    {
        Wait.Within(() => SpeichernFreigegeben == erwartet, Wait.DefaultTimeout);
        return SpeichernFreigegeben;
    }

    /// <summary>Speichert in der Erwartung, dass die Prüfung ablehnt, und liefert die Meldung, sobald sie
    /// <paramref name="enthaelt"/> enthält – sonst die tatsächliche (leer, wenn keine kam).</summary>
    public string SpeichernAbgelehnt(string enthaelt)
    {
        fenster.ActivateById("Befehlsleiste.Speichern");
        Wait.Within(() => Fehlermeldung.Contains(enthaelt, StringComparison.Ordinal), Wait.DefaultTimeout);
        hauptfenster.WarteBisRuhig();
        return Fehlermeldung;
    }

    public void Suchen(string begriff) =>
        fenster.FindById($"{_listenPraefix}.Suche").Patterns.Value.Pattern.SetValue(begriff);

    /// <summary>Sucht nach <paramref name="name"/> und liest den Eintrag, sobald er in der Liste steht.</summary>
    public T Eintrag<T>(string name, Func<AutomationElement, T> lesen) where T : class
    {
        Suchen(name);
        return Wait.UntilFound(() => Zeile(name, lesen), Wait.DefaultTimeout, $"'{name}' in der Liste");
    }

    /// <summary>Ob die Suche nach <paramref name="name"/> keinen Eintrag mehr findet.</summary>
    public bool NichtMehrGelistetAbwarten(string name)
    {
        Suchen(name);
        return Wait.Within(() => Zeile(name, e => e) is null, Wait.DefaultTimeout);
    }

    /// <summary>Wählt den Eintrag in der Liste und wartet, bis das Formular ihn zeigt.</summary>
    public void Auswaehlen(string name)
    {
        Eintrag(name, e => e).Activate();
        FormularAbwarten(name);
    }

    /// <summary>Wählt den Eintrag in der Liste, wie sie gerade steht, ohne zu suchen und ohne auf das Formular zu warten – bei
    /// ungespeicherten Änderungen erscheint erst die Rückfrage (#812).</summary>
    public void Anklicken(string name) =>
        // Nur die gebauten Zeilen: ReadAllItems rollte eine lange Liste weiter, und der gefundene Eintrag wäre weggeräumt
        Wait.UntilFound(() => Zeilen().FirstOrDefault(e => e.TextOf($"{_listenPraefix}.ListeName") == name),
            Wait.DefaultTimeout, $"'{name}' in der Liste").Activate();

    /// <summary>Die Namen der ersten <paramref name="anzahl"/> Einträge, ohne die ganze Liste zu durchlaufen.</summary>
    public IReadOnlyList<string> ErsteEintraege(int anzahl) =>
        [.. Zeilen().Take(anzahl).Select(e => e.TextOf($"{_listenPraefix}.ListeName"))];

    private AutomationElement[] Zeilen() => fenster.FindById($"{_listenPraefix}.Liste")
        .FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.ListItem));

    /// <summary>Wartet, bis die Liste <paramref name="name"/> als gewählt zeigt, und liefert sonst den gewählten Eintrag.</summary>
    public string GewaehltAbwarten(string name)
    {
        string Gewaehlt() => fenster.FindById($"{_listenPraefix}.Liste")
            .ReadAllItems(e => e.Patterns.SelectionItem.Pattern.IsSelected.Value ? e.TextOf($"{_listenPraefix}.ListeName") : null)
            .FirstOrDefault() ?? string.Empty;
        Wait.Within(() => Gewaehlt() == name, Wait.DefaultTimeout);
        return Gewaehlt();
    }

    /// <summary>Wartet, bis das Formular <paramref name="name"/> zeigt.</summary>
    public void FormularAbwarten(string name) =>
        Wait.Until(() => fenster.TryFindById($"{praefix}.Name") is not null && Wert("Name") == name,
            Wait.DefaultTimeout, $"Formular zeigt '{name}'");

    /// <summary>Löscht den gewählten Eintrag über die Befehlsleiste und beantwortet die Rückfrage.</summary>
    public void Loeschen(bool bestaetigen)
    {
        fenster.ActivateById("Befehlsleiste.Loeschen");
        var dialog = Dialog.WaitFor(fenster, loeschdialog);
        if (bestaetigen) dialog.Confirm();
        else dialog.Close();

        Wait.Until(() => Dialog.FindOpen(fenster).All(d => d.Title != loeschdialog), Wait.DefaultTimeout,
            $"Dialog '{loeschdialog}' geschlossen");
        hauptfenster.WarteBisRuhig();
    }

    /// <summary>Löscht in der Erwartung, dass der Eintrag gesperrt ist: liefert die Meldung, sobald sie
    /// <paramref name="enthaelt"/> enthält – sonst die tatsächliche. Eine Rückfrage darf dabei nicht erscheinen (#559).</summary>
    public string LoeschenAbgelehnt(string enthaelt)
    {
        fenster.ActivateById("Befehlsleiste.Loeschen");
        Wait.Within(() => Fehlermeldung.Contains(enthaelt, StringComparison.Ordinal), Wait.DefaultTimeout);
        hauptfenster.WarteBisRuhig();
        // Offen gelassen, hielte der Dialog jeden weiteren Test der Klasse auf – erst schließen, dann melden
        var dialog = Dialog.FindOpen(fenster).FirstOrDefault(d => d.Title == loeschdialog);
        if (dialog is not null)
        {
            try
            {
                throw new InvalidOperationException(
                    $"Dialog '{loeschdialog}' erschien trotz Sperre. Dialogtext: '{Diagnose.LesenOderGrund(() => string.Join(" ", dialog.Element.DisplayedTexts()))}'. " +
                    $"Fehlermeldung der Seite: '{Diagnose.LesenOderGrund(() => Fehlermeldung)}'.");
            }
            finally { dialog.Close(); }
        }
        return Fehlermeldung;
    }

    /// <summary>Text des Formularfelds <c>&lt;Präfix&gt;.<paramref name="feld"/></c>.</summary>
    public string Wert(string feld) =>
        fenster.FindById($"{praefix}.{feld}").Patterns.Value.Pattern.Value.ValueOrDefault ?? string.Empty;

    public void WertSetzen(string feld, string wert) =>
        fenster.FindById($"{praefix}.{feld}").Patterns.Value.Pattern.SetValue(wert);

    /// <summary>Ob die Checkbox <c>&lt;Präfix&gt;.<paramref name="feld"/></c> gesetzt ist.</summary>
    public bool Schalter(string feld) =>
        fenster.FindById($"{praefix}.{feld}").Patterns.Toggle.Pattern.ToggleState.Value == FlaUI.Core.Definitions.ToggleState.On;

    /// <summary>Setzt die Checkbox <c>&lt;Präfix&gt;.<paramref name="feld"/></c> auf <paramref name="aktiv"/>.</summary>
    public void SchalterSetzen(string feld, bool aktiv)
    {
        if (Schalter(feld) != aktiv)
            fenster.FindById($"{praefix}.{feld}").Patterns.Toggle.Pattern.Toggle();
    }

    /// <summary>Wert des Schiebereglers <c>&lt;Präfix&gt;.<paramref name="feld"/></c>.</summary>
    public int Regler(string feld) => (int)fenster.FindById($"{praefix}.{feld}").Patterns.RangeValue.Pattern.Value.Value;

    public void ReglerSetzen(string feld, int wert) =>
        fenster.FindById($"{praefix}.{feld}").Patterns.RangeValue.Pattern.SetValue(wert);

    /// <summary>Wählt in der Auswahlliste <c>&lt;Präfix&gt;.<paramref name="feld"/></c> den Eintrag, der
    /// <paramref name="text"/> anzeigt.</summary>
    public void Auswahl(string feld, string text) => fenster.FindById($"{praefix}.{feld}").AsComboBox().SelectItem(text);

    /// <summary>Der gewählte Eintrag der Auswahlliste <c>&lt;Präfix&gt;.<paramref name="feld"/></c>; leer ohne Wahl.</summary>
    public string AuswahlGewaehlt(string feld) =>
        fenster.FindById($"{praefix}.{feld}").AsComboBox().SelectedItem?.DisplayedTexts().FirstOrDefault() ?? string.Empty;

    /// <summary>Die Einträge der Auswahlliste <c>&lt;Präfix&gt;.<paramref name="feld"/></c>, wie sie jetzt angeboten werden (#709).</summary>
    public IReadOnlyList<string> AuswahlAngebot(string feld)
    {
        var auswahl = fenster.FindById($"{praefix}.{feld}").AsComboBox();
        auswahl.Expand();
        try { return auswahl.ReadAllItems(i => i.DisplayedTexts().FirstOrDefault()); }
        finally { auswahl.Collapse(); }
    }

    private T? Zeile<T>(string name, Func<AutomationElement, T> lesen) where T : class =>
        fenster.FindById($"{_listenPraefix}.Liste")
            .ReadAllItems(e => e.TextOf($"{_listenPraefix}.ListeName") == name ? lesen(e) : null)
            .FirstOrDefault();
}
