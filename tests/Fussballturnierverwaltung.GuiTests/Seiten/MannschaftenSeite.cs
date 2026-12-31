using FlaUI.Core.AutomationElements;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Eine Zeile der Mannschaftsliste, soweit die Tests sie lesen.</summary>
public sealed record MannschaftsEintrag(string Name, string Kurzname, int Offensiv);

/// <summary>Seitenobjekt „Mannschaften“ (#523): Liste durchsuchen, Formular ausfüllen, speichern und löschen über die
/// Befehlsleiste. Die Liste zeigt alle Mannschaften des Seeds, darum filtert jeder Zugriff erst per Suchfeld auf den
/// eindeutigen Testnamen.</summary>
public sealed class MannschaftenSeite(Window fenster, Hauptfenster hauptfenster)
{
    private const string LOESCHDIALOG = "Mannschaft löschen";

    public StammdatenEditor Editor => new(fenster, hauptfenster, "Mannschaften", LOESCHDIALOG);

    public string Name => Wert("Mannschaften.Name");
    public string Kurzname => Wert("Mannschaften.Kurzname");

    /// <summary>„Angelegt/Geändert von … am …“ am Fuß des Formulars (#660).</summary>
    public string Protokoll => fenster.TextOf("Protokoll.Angaben");

    public string LandFilter => fenster.AuswahlAnzeigeVon("Mannschaften.LandFilter");

    public string VerbandFilter => fenster.AuswahlAnzeigeVon("Mannschaften.VerbandFilter");

    // Meldungen und Speichern-Freigabe folgen einer Eingabe nicht sofort (UIA-Baum und CanExecute ziehen über
    // Ereignisse nach). Die …Abwarten-Methoden warten darum bis zum erwarteten Zustand und liefern dann den
    // tatsächlichen – ein Fehlschlag zeigt so den echten Wert statt einer Zeitüberschreitung.

    /// <summary>Die Meldungen der Live-Prüfung, sobald sie <paramref name="erwartet"/> entsprechen (Reihenfolge egal).</summary>
    public IReadOnlyList<string> FehlerAbwarten(params string[] erwartet) => Wait.UntilExpected(
        () => Fehler, ist => ist.Order().SequenceEqual(erwartet.Order()), Wait.DefaultTimeout);

    public bool SpeichernFreigabeAbwarten(bool erwartet)
    {
        Wait.Within(() => SpeichernFreigegeben == erwartet, Wait.DefaultTimeout);
        return SpeichernFreigegeben;
    }

    /// <summary>Ob die Suche nach <paramref name="name"/> keinen Eintrag mehr findet.</summary>
    public bool NichtMehrGelistetAbwarten(string name)
    {
        Suchen(name);
        return Wait.Within(() => Eintraege().All(e => e.Name != name), Wait.DefaultTimeout);
    }

    private IReadOnlyList<string> Fehler => Meldungen.Fehler;

    /// <summary>Die Meldungsleiste des Formulars.</summary>
    public MeldungsLeiste Meldungen => new(fenster, "Mannschaften");

    /// <summary>Das Formularfeld <c>Mannschaften.&lt;feld&gt;</c>, etwa für <see cref="Feldmarkierung"/>.</summary>
    public AutomationElement Feld(string feld) => fenster.FindById($"Mannschaften.{feld}");

    private bool SpeichernFreigegeben => fenster.FindById("Befehlsleiste.Speichern").IsEnabled;

    public void Neu() => fenster.ActivateById("Befehlsleiste.Neu");

    public void NameEingeben(string name) => WertSetzen("Mannschaften.Name", name);
    public void KurznameEingeben(string kurzname) => WertSetzen("Mannschaften.Kurzname", kurzname);

    public void OffensivSetzen(int wert) =>
        fenster.FindById("Mannschaften.Offensiv").Patterns.RangeValue.Pattern.SetValue(wert);

    // ── Spielweise (#667) ─────────────────────────────────────────────────
    // Knöpfe als RadioButtons mit den AutomationIds Mannschaften.Grundausrichtung.<Wert> bzw.
    // Mannschaften.Flexibilitaet.<Wert> (Enum-Namen); gewählt ist, wessen SelectionItem IsSelected meldet.

    private static readonly string[] _grundausrichtungen = ["SehrDefensiv", "Defensiv", "Ausgeglichen", "Offensiv", "SehrOffensiv"];
    private static readonly string[] _flexibilitaeten = ["Starr", "Normal", "Flexibel"];
    private static readonly string[] _konditionen = ["Schwach", "Normal", "Stark"];
    private static readonly string[] _nervenstaerken = ["Schwach", "Normal", "Stark"];

    public void GrundausrichtungWaehlen(string wert) => fenster.ActivateById($"Mannschaften.Grundausrichtung.{wert}");
    public void FlexibilitaetWaehlen(string wert) => fenster.ActivateById($"Mannschaften.Flexibilitaet.{wert}");
    public void KonditionWaehlen(string wert) => fenster.ActivateById($"Mannschaften.Kondition.{wert}");
    public void NervenstaerkeWaehlen(string wert) => fenster.ActivateById($"Mannschaften.Nervenstaerke.{wert}");

    /// <summary>Die gewählte Grundausrichtung, sobald es <paramref name="erwartet"/> ist.</summary>
    public string GrundausrichtungAbwarten(string erwartet) => GewaehltAbwarten("Grundausrichtung", _grundausrichtungen, erwartet);

    /// <summary>Die gewählte Flexibilität, sobald es <paramref name="erwartet"/> ist.</summary>
    public string FlexibilitaetAbwarten(string erwartet) => GewaehltAbwarten("Flexibilitaet", _flexibilitaeten, erwartet);

    /// <summary>Die gewählte Kondition (#677), sobald es <paramref name="erwartet"/> ist.</summary>
    public string KonditionAbwarten(string erwartet) => GewaehltAbwarten("Kondition", _konditionen, erwartet);

    /// <summary>Die gewählte Nervenstärke (#669), sobald es <paramref name="erwartet"/> ist.</summary>
    public string NervenstaerkeAbwarten(string erwartet) => GewaehltAbwarten("Nervenstaerke", _nervenstaerken, erwartet);

    /// <summary>Der Hinweis zum Rating-Vorschlag, sobald er <paramref name="erwartet"/> lautet.</summary>
    public string VorschlagAbwarten(string erwartet)
    {
        Wait.Within(() => VorschlagText == erwartet, Wait.DefaultTimeout);
        return VorschlagText;
    }

    /// <summary>Ob „Übernehmen“ zu sehen ist, sobald das <paramref name="erwartet"/> entspricht.</summary>
    public bool UebernehmenSichtbarAbwarten(bool erwartet)
    {
        Wait.Within(() => UebernehmenSichtbar == erwartet, Wait.DefaultTimeout);
        return UebernehmenSichtbar;
    }

    public void VorschlagUebernehmen() => fenster.ActivateById("Mannschaften.VorschlagUebernehmen");

    private string VorschlagText => fenster.TextOf("Mannschaften.SpielweiseVorschlag");
    private bool UebernehmenSichtbar => fenster.TryFindById("Mannschaften.VorschlagUebernehmen") is not null;

    private string GewaehltAbwarten(string feld, string[] werte, string erwartet)
    {
        string Gewaehlt() => string.Join(",", werte.Where(w =>
            fenster.TryFindById($"Mannschaften.{feld}.{w}")?.Patterns.SelectionItem.PatternOrDefault?.IsSelected.ValueOrDefault == true));
        Wait.Within(() => Gewaehlt() == erwartet, Wait.DefaultTimeout);
        return Gewaehlt();
    }

    /// <summary>Speichert und wartet, bis die Seite neu geladen hat. Der gesperrte Speichern-Knopf zeigt nur, dass der
    /// Klick angekommen ist – der Befehl ist auch während der Ausführung gesperrt; das Ende meldet der Ladezustand,
    /// weil der Editor als Vorgang speichert (#597). Lehnt die App das Speichern ab, scheitert der Aufruf mit
    /// ihrer Meldung (#703).</summary>
    public void Speichern()
    {
        fenster.ActivateById("Befehlsleiste.Speichern");
        var meldungen = new MeldungsLeiste(fenster, "Mannschaften");
        // Scheitert das Speichern schnell, ist der Knopf schon wieder freigegeben – dann steht die Meldung da
        Wait.Until(() => !SpeichernFreigegeben || meldungen.Speicherfehler.Length > 0, Wait.DefaultTimeout,
            "Speichern gestartet (Knopf gesperrt)");
        hauptfenster.WarteBisRuhig();
        meldungen.SpeicherfehlerMelden();
    }

    public void Abbrechen() => fenster.ActivateById("Befehlsleiste.Abbrechen");

    /// <summary>Legt eine Mannschaft an; Art und Land bleiben auf der Vorgabe des Formulars.</summary>
    public void Anlegen(string name, string kurzname, int offensiv)
    {
        Neu();
        NameEingeben(name);
        KurznameEingeben(kurzname);
        OffensivSetzen(offensiv);
        Speichern();
    }

    /// <summary>Filtert die Liste über das Suchfeld (Name, Kurzname oder Land enthält den Begriff).</summary>
    public void Suchen(string begriff) => WertSetzen("Mannschaften.Suche", begriff);

    /// <summary>Die Einträge der aktuell gefilterten Liste.</summary>
    public IReadOnlyList<MannschaftsEintrag> Eintraege() =>
        fenster.FindById("Mannschaften.Liste").ReadAllItems(e => e.TryFindById("Mannschaften.ListeName") is null
            ? null
            : new MannschaftsEintrag(
                e.TextOf("Mannschaften.ListeName"),
                e.TextOf("Mannschaften.ListeKurzname"),
                int.Parse(e.TextOf("Mannschaften.ListeOffensiv"))));

    /// <summary>Sucht nach <paramref name="name"/> und liefert den Eintrag, sobald er in der Liste steht.</summary>
    public MannschaftsEintrag Eintrag(string name)
    {
        Suchen(name);
        return Wait.UntilFound(() => Eintraege().FirstOrDefault(e => e.Name == name), Wait.DefaultTimeout,
            $"Mannschaft '{name}' in der Liste");
    }

    /// <summary>Wählt die Mannschaft in der Liste und wartet, bis das Formular sie zeigt.</summary>
    public void Auswaehlen(string name)
    {
        Suchen(name);
        var zeile = Wait.UntilFound(
            () => fenster.FindById("Mannschaften.Liste")
                .ReadAllItems(e => e.TextOf("Mannschaften.ListeName") == name ? e : null)
                .FirstOrDefault(),
            Wait.DefaultTimeout,
            $"Mannschaft '{name}' in der Liste");
        zeile.Activate();
        Wait.Until(() => fenster.TryFindById("Mannschaften.Name") is not null && Name == name, Wait.DefaultTimeout,
            $"Formular zeigt '{name}'");
    }

    /// <summary>Löscht die gewählte Mannschaft über die Befehlsleiste und beantwortet die Rückfrage.</summary>
    public void Loeschen(bool bestaetigen)
    {
        fenster.ActivateById("Befehlsleiste.Loeschen");
        var dialog = Dialog.WaitFor(fenster, LOESCHDIALOG);
        if (bestaetigen) dialog.Confirm();
        else dialog.Close();

        Wait.Until(() => Dialog.FindOpen(fenster).All(d => d.Title != LOESCHDIALOG), Wait.DefaultTimeout,
            $"Dialog '{LOESCHDIALOG}' geschlossen");
        hauptfenster.WarteBisRuhig();
    }

    private string Wert(string automationId) =>
        fenster.FindById(automationId).Patterns.Value.Pattern.Value.ValueOrDefault ?? string.Empty;

    private void WertSetzen(string automationId, string wert) =>
        fenster.FindById(automationId).Patterns.Value.Pattern.SetValue(wert);
}
