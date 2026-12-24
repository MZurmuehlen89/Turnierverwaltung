using FlaUI.Core.AutomationElements;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Eine Zeile der Eintragsliste; <see cref="Abschnitt"/> ist das Trennband, mit dem ein Abschnitt der
/// Ligapyramide an dieser Zeile beginnt („Oben · Spielklasse 1“), sonst null.</summary>
public sealed record RanglistenEintrag(int Rang, string Mannschaft, string? Abschnitt = null);

/// <summary>Eine Zeile der Abschnittstabelle; „von Platz“ berechnet die Seite aus dem Abschnitt davor.</summary>
public sealed record LigaAbschnitt(string Name, int Spielklasse, int BisPlatz, int VonPlatz);

/// <summary>Seitenobjekt „Ranglisten“ (#535): links die Ranglisten, rechts der Editor mit Eintragsliste (Hinzufügen
/// per Suchbox, Markieren, Umsortieren, Suchen) und der aufklappbaren Ligapyramide (Abschnitte, Pokalsieger).</summary>
public sealed class RanglistenSeite(Window fenster, Hauptfenster hauptfenster)
{
    private const string EINTRAEGE = "Ranglisten.Eintraege";
    private const string EINTRAG_NAME = "Ranglisten.EintragName";
    private const string EINTRAG_RANG = "Ranglisten.EintragRang";

    // Was die Seite nach einer Eingabe zeigt, zieht über Ereignisse nach. Die …Abwarten-Methoden warten darum bis zum
    // erwarteten Zustand und liefern dann den tatsächlichen – ein Fehlschlag zeigt so den echten Wert.

    public StammdatenEditor Editor { get; } = new(fenster, hauptfenster, "Ranglisten", "Rangliste löschen");

    private const string POKALSIEGER = "Ranglisten.Pokalsieger";

    public MannschaftsAuswahl Pokalsieger { get; } = new(fenster, POKALSIEGER);

    private readonly MannschaftsAuswahl _hinzufuegen = new(fenster, "Ranglisten.Hinzufuegen");

    /// <summary>Legt eine Rangliste mit <paramref name="mannschaften"/> in dieser Reihenfolge an.</summary>
    public void Anlegen(string name, params string[] mannschaften)
    {
        Editor.Neu();
        Editor.WertSetzen("Name", name);
        foreach (var mannschaft in mannschaften)
            MannschaftHinzufuegen(mannschaft);
        Editor.Speichern();
    }

    /// <summary>Fügt die Mannschaft bzw. bei einer Länder-Rangliste das Land hinter dem markierten Eintrag ein (sonst am
    /// Ende); danach ist sie markiert.</summary>
    public void MannschaftHinzufuegen(string mannschaft)
    {
        _hinzufuegen.Waehlen(mannschaft);
        Wait.Until(() => Eintraege().Any(e => e.Mannschaft == mannschaft), Wait.DefaultTimeout,
            $"'{mannschaft}' in der Rangliste");
    }

    /// <summary>Der Verbandsfilter beim Hinzufügen; er steht erst mit dem Editor da.</summary>
    public string VerbandFilter => fenster.AuswahlAnzeigeVon("Ranglisten.VerbandFilter");

    // ── Art (#729) ────────────────────────────────────────────────────────────

    /// <summary>Die gewählte Art („Mannschaften“ oder „Länder“).</summary>
    public string Art => fenster.FindById("Ranglisten.Art").AsComboBox().SelectedItem?.Text ?? string.Empty;

    public void ArtWaehlen(string art) => Editor.Auswahl("Art", art);

    /// <summary>Ob die Art noch wählbar ist, sobald sie <paramref name="erwartet"/> entspricht.</summary>
    public bool ArtWaehlbarAbwarten(bool erwartet)
    {
        Wait.Within(() => fenster.FindById("Ranglisten.Art").IsEnabled == erwartet, Wait.DefaultTimeout);
        return fenster.FindById("Ranglisten.Art").IsEnabled;
    }

    /// <summary>Kopf der Namensspalte der Eintragsliste („Mannschaft“ bzw. „Land“), sobald er <paramref name="erwartet"/> lautet.</summary>
    public string SpaltenKopfAbwarten(string erwartet) =>
        Abwarten(() => fenster.FindById("Ranglisten.SpaltenKopf").NameOrEmpty(), ist => ist == erwartet);

    /// <summary>Ob der Bereich Ligapyramide sichtbar ist, sobald er <paramref name="erwartet"/> entspricht.</summary>
    public bool LigapyramideSichtbarAbwarten(bool erwartet) =>
        Abwarten(() => fenster.TryFindById("Ranglisten.Ligapyramide") is not null, ist => ist == erwartet);

    /// <summary>Was die Liste links unter dem Namen zeigt („3 Einträge“), sobald die Rangliste dort steht.</summary>
    public string Anzahl(string name) => Editor.Eintrag(name, e => e.TextOf("Ranglisten.ListeAnzahl"));

    // ── Eintragsliste ─────────────────────────────────────────────────────────

    public IReadOnlyList<RanglistenEintrag> Eintraege() =>
        Liste.ReadAllItems(e => e.TryFindById(EINTRAG_NAME) is null
            ? null
            : new RanglistenEintrag(
                int.Parse(e.TextOf(EINTRAG_RANG)),
                e.TextOf(EINTRAG_NAME),
                e.TryFindById("Ranglisten.AbschnittBeginn")?.NameOrEmpty()));

    public IReadOnlyList<RanglistenEintrag> EintraegeAbwarten(params RanglistenEintrag[] erwartet) =>
        Abwarten(Eintraege, ist => ist.SequenceEqual(erwartet));

    /// <summary>Die Mannschaften in Listenreihenfolge, sobald sie <paramref name="erwartet"/> entsprechen.</summary>
    public IReadOnlyList<string> ReihenfolgeAbwarten(params string[] erwartet) =>
        Abwarten<IReadOnlyList<string>>(() => [.. Eintraege().Select(e => e.Mannschaft)], ist => ist.SequenceEqual(erwartet));

    /// <summary>Der Zusatzwert („Punkte“, z. B. FIFA-Punkte) des Eintrags <paramref name="mannschaft"/>; „0“ ohne Wert (#662).</summary>
    public string EintragPunkte(string mannschaft) =>
        Zeile(mannschaft).FindFirstDescendant(cf => cf.ByAutomationId("Ranglisten.EintragPunkte"))
            ?.Patterns.Value.Pattern.Value.ValueOrDefault ?? string.Empty;

    public void EintragPunkteSetzen(string mannschaft, string punkte) =>
        Zeile(mannschaft).FindFirstDescendant(cf => cf.ByAutomationId("Ranglisten.EintragPunkte"))!
            .Patterns.Value.Pattern.SetValue(punkte);

    private AutomationElement Zeile(string mannschaft) =>
        Liste.FindItem(e => e.TextOf(EINTRAG_NAME) == mannschaft)
        ?? throw new InvalidOperationException($"'{mannschaft}' steht nicht in der Rangliste.");

    /// <summary>Markiert genau diese Einträge (wie Strg + Klick).</summary>
    public void Markieren(params string[] mannschaften)
    {
        for (int i = 0; i < mannschaften.Length; i++)
        {
            string mannschaft = mannschaften[i];
            var zeile = Liste.FindItem(e => e.TextOf(EINTRAG_NAME) == mannschaft)
                ?? throw new InvalidOperationException($"'{mannschaft}' steht nicht in der Rangliste.");
            var auswahl = zeile.Patterns.SelectionItem.Pattern;
            if (i == 0) auswahl.Select();
            else auswahl.AddToSelection();
        }
        Wait.Until(() => Markierte().Order().SequenceEqual(mannschaften.Order()), Wait.DefaultTimeout,
            $"markiert: {string.Join(", ", mannschaften)}");
    }

    public IReadOnlyList<string> MarkierteAbwarten(params string[] erwartet) =>
        Abwarten(Markierte, ist => ist.SequenceEqual(erwartet));

    public void Hoch() => fenster.ActivateById("Ranglisten.Hoch");

    public void Runter() => fenster.ActivateById("Ranglisten.Runter");

    public void AufRangVerschieben(int rang)
    {
        fenster.FindById("Ranglisten.ZielRang").Patterns.RangeValue.Pattern.SetValue(rang);
        fenster.ActivateById("Ranglisten.AufRang");
    }

    public void Entfernen() => fenster.ActivateById("Ranglisten.Entfernen");

    /// <summary>„In Liste suchen“: springt zum ersten Treffer und markiert ihn, filtert aber nicht.</summary>
    public void InListeSuchen(string text) =>
        fenster.FindById("Ranglisten.InListeSuchen").Patterns.Value.Pattern.SetValue(text);

    public bool KeinTrefferAbwarten() =>
        Wait.Within(() => fenster.TryFindById("Ranglisten.KeinTreffer") is not null, Wait.DefaultTimeout);

    private AutomationElement Liste => fenster.FindById(EINTRAEGE);

    private IReadOnlyList<string> Markierte() =>
        Liste.ReadAllItems(e => e.Patterns.SelectionItem.Pattern.IsSelected.Value ? e.TextOf(EINTRAG_NAME) : null);

    // ── Ligapyramide ──────────────────────────────────────────────────────────

    /// <summary>Klappt den Bereich auf; er ist bei jedem Ranglistenwechsel und nach dem Speichern wieder zu.</summary>
    public void LigapyramideAufklappen()
    {
        fenster.FindById("Ranglisten.Ligapyramide").Patterns.ExpandCollapse.Pattern.Expand();
        Wait.Until(() => fenster.TryFindById("Ranglisten.AbschnittHinzufuegen") is not null, Wait.DefaultTimeout,
            "Ligapyramide aufgeklappt");
        InhaltStehtStill();
    }

    // Der Expander lässt den Inhalt ~0,4 s einrollen; die Elemente stehen sofort im UIA-Baum, die Pokalsieger-Box ist
    // aber anfangs 0–4 px hoch und rutscht dann ~130 px nach unten (CI-Messung, #534). Ein Klick in dieser Zeit
    // scheitert an NoClickablePointException oder trifft eine alte Position – darum warten, bis sie stillsteht.
    private void InhaltStehtStill()
    {
        System.Drawing.Rectangle? zuletzt = null;
        Wait.UntilStable(() =>
        {
            var jetzt = fenster.FindById(POKALSIEGER).BoundingRectangle;
            bool still = jetzt.Height > 0 && jetzt == zuletzt;
            zuletzt = jetzt;
            return still;
        }, TimeSpan.FromMilliseconds(300), Wait.DefaultTimeout, "Inhalt der Ligapyramide steht still");
    }

    /// <summary>Hängt einen Abschnitt an: eine Spielklasse tiefer als der letzte, bis zum Listenende.</summary>
    public void AbschnittHinzufuegen()
    {
        int vorher = AbschnittsFelder("Name").Count;
        fenster.ActivateById("Ranglisten.AbschnittHinzufuegen");
        Wait.Until(() => AbschnittsFelder("Name").Count == vorher + 1, Wait.DefaultTimeout, "Abschnitt angehängt");
    }

    public void AbschnittBenennen(int index, string name) =>
        AbschnittsFelder("Name")[index].Patterns.Value.Pattern.SetValue(name);

    public void AbschnittSpielklasseSetzen(int index, int spielklasse) =>
        AbschnittsFelder("Spielklasse")[index].Patterns.RangeValue.Pattern.SetValue(spielklasse);

    public void AbschnittBisPlatzSetzen(int index, int bisPlatz) =>
        AbschnittsFelder("BisPlatz")[index].Patterns.RangeValue.Pattern.SetValue(bisPlatz);

    public IReadOnlyList<LigaAbschnitt> AbschnitteAbwarten(params LigaAbschnitt[] erwartet) =>
        Abwarten(Abschnitte, ist => ist.SequenceEqual(erwartet));

    /// <summary>Die Fehler der Live-Prüfung in der Meldungsleiste, sobald sie <paramref name="erwartet"/> entsprechen.</summary>
    public IReadOnlyList<string> AbschnittsFehlerAbwarten(params string[] erwartet) =>
        Abwarten<IReadOnlyList<string>>(() => new MeldungsLeiste(fenster, "Ranglisten").Fehler,
            ist => ist.SequenceEqual(erwartet));

    /// <summary>Der Überhang-Hinweis (Speichern bleibt möglich), sobald er <paramref name="erwartet"/> lautet.</summary>
    public string HinweisAbwarten(string erwartet) =>
        Abwarten(() => new MeldungsLeiste(fenster, "Ranglisten").Hinweis, ist => ist == erwartet);

    public bool SpeichernFreigabeAbwarten(bool erwartet)
    {
        Wait.Within(() => Editor.SpeichernFreigegeben == erwartet, Wait.DefaultTimeout);
        return Editor.SpeichernFreigegeben;
    }

    public void PokalsiegerEntfernen() => fenster.ActivateById("Ranglisten.PokalsiegerEntfernen");

    private IReadOnlyList<LigaAbschnitt> Abschnitte()
    {
        var namen = AbschnittsFelder("Name");
        var klassen = AbschnittsFelder("Spielklasse");
        var bis = AbschnittsFelder("BisPlatz");
        var von = AbschnittsFelder("VonPlatz");
        return [.. Enumerable.Range(0, namen.Count).Select(i => new LigaAbschnitt(
            namen[i].Patterns.Value.Pattern.Value.ValueOrDefault ?? string.Empty,
            (int)klassen[i].Patterns.RangeValue.Pattern.Value.Value,
            (int)bis[i].Patterns.RangeValue.Pattern.Value.Value,
            int.Parse(von[i].NameOrEmpty())))];
    }

    /// <summary>Feld <paramref name="feld"/> (<c>Name</c>, <c>Spielklasse</c>, <c>BisPlatz</c>) des Abschnitts
    /// <paramref name="index"/> – für die Feldmarkierung (#601).</summary>
    public AutomationElement AbschnittsFeld(string feld, int index) => AbschnittsFelder(feld)[index];

    /// <summary>Die Meldungsleiste des Editors.</summary>
    public MeldungsLeiste Meldungen => new(fenster, "Ranglisten");

    private IReadOnlyList<AutomationElement> AbschnittsFelder(string feld) => fenster.FindAllById($"Ranglisten.Abschnitt{feld}");

    private static T Abwarten<T>(Func<T> lesen, Func<T, bool> erfuellt)
    {
        Wait.Within(() => erfuellt(lesen()), Wait.DefaultTimeout);
        return lesen();
    }
}
