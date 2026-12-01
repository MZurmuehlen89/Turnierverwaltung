using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Reiter „Runden“ der Turnierliste: Runden anlegen, bearbeiten und entfernen, Übergangsregeln zwischen den
/// Runden und die Vorgabe „Paarung fest vorgegeben“. Alle Änderungen bleiben im Formular, bis „Speichern“ sie als
/// Ganzes schreibt.</summary>
public sealed class RundenReiter(Window fenster, Hauptfenster hauptfenster)
{
    public bool SpeichernFreigegeben => fenster.FindById("Befehlsleiste.Speichern").IsEnabled;

    public IReadOnlyList<string> Rundennamen =>
        fenster.FindById("Runden.Liste").ReadAllItems(e => e.TextOf("Runden.ListeName"));

    public string Name => fenster.FindById("Runden.Name").Patterns.Value.Pattern.Value.ValueOrDefault ?? string.Empty;

    private IReadOnlyList<string> Fehler => Meldungen.Fehler;

    /// <summary>Die Meldungsleiste des Reiters.</summary>
    public MeldungsLeiste Meldungen => new(fenster, "Runden");

    /// <summary>Ein Feld der gewählten Runde, z. B. „Eingang“ (Kennung ohne <c>Runden.</c>) – für die Feldmarkierung.</summary>
    public AutomationElement Feld(string feld) => fenster.FindById($"Runden.{feld}");

    /// <summary>„Platz von“ bzw. „bis“ (<paramref name="feld"/> = <c>PlatzVon</c>/<c>PlatzBis</c>) in Zeile
    /// <paramref name="zeile"/> der offenen Übergangsregel. Wartet auf die Zeile: die App füllt die Zeilen erst nach der
    /// Wahl des Ziels vor – sofort gesucht, war die Liste im CI-Lauf von #668 noch leer (Index außerhalb des Bereichs).</summary>
    public AutomationElement RegelFeld(string feld, int zeile) => Wait.UntilFound(
        () => fenster.FindAllById($"Runden.Regel{feld}").ElementAtOrDefault(zeile),
        Wait.DefaultTimeout,
        $"Zeile {zeile} der Übergangsregel ('{feld}')");

    /// <summary>Die Fehleranzahl am Symbol der Runde in der Liste (#601), sobald sie <paramref name="erwartet"/> ist; leer =
    /// kein Symbol.</summary>
    public string FehlerAnzahlAbwarten(string runde, string erwartet)
    {
        Wait.Within(() => FehlerAnzahl(runde) == erwartet, Wait.DefaultTimeout);
        return FehlerAnzahl(runde);
    }

    private string FehlerAnzahl(string runde) =>
        fenster.FindById("Runden.Liste")
            .ReadAllItems(e => e.TextOf("Runden.ListeName") == runde ? e.TextOf("Runden.ListeFehler") : null)
            .Single();

    /// <summary>Die Marke der Runde in der Liste (#167: „Vorschlag“, „Vorschlag · Fehler“, „Regel“), sobald sie
    /// <paramref name="erwartet"/> ist; leer = keine Marke.</summary>
    public string MarkeAbwarten(string runde, string erwartet)
    {
        Wait.Within(() => Marke(runde) == erwartet, Wait.DefaultTimeout);
        return Marke(runde);
    }

    private string Marke(string runde) =>
        fenster.FindById("Runden.Liste")
            .ReadAllItems(e => e.TextOf("Runden.ListeName") == runde ? e.TextOf("Runden.ListeMarke") : null)
            .Single();

    /// <summary>Beschreibung der Vorschlags-Option <paramref name="position"/> (ab 0) der gewählten Runde, sobald der
    /// Vorschlag da ist; leer, wenn keiner da ist (der Block ist dann eingeklappt und nicht im UIA-Baum).</summary>
    public string VorschlagTextAbwarten(int position = 0)
    {
        Wait.Within(() => Vorschlagstexte.Count > position, Wait.DefaultTimeout);
        return Vorschlagstexte.ElementAtOrDefault(position) ?? string.Empty;
    }

    /// <summary>Wartet, bis die gewählte Runde keinen Vorschlag mehr zeigt.</summary>
    public bool VorschlagVerschwindetAbwarten() => Wait.Within(() => Vorschlagstexte.Count == 0, Wait.DefaultTimeout);

    private IReadOnlyList<string> Vorschlagstexte =>
        [.. fenster.FindAllById("Runden.VorschlagText").Select(e => e.Name ?? string.Empty)];

    /// <summary>Der Hinweis zum Vorschlag der gewählten Runde, leer ohne Hinweis.</summary>
    public string VorschlagHinweis => fenster.TextOf("Runden.VorschlagHinweis");

    /// <summary>Wartet, bis der Vorschlag der gewählten Runde genau <paramref name="anzahl"/> Optionen zeigt (#723).</summary>
    public bool VorschlagOptionenAbwarten(int anzahl) => Wait.Within(() => Vorschlagstexte.Count == anzahl, Wait.DefaultTimeout);

    /// <summary>Die Herkunftsangaben der Vorschlags-Optionen der gewählten Runde in Reihenfolge, sobald es <paramref name="anzahl"/> sind (#723).</summary>
    public IReadOnlyList<string> VorschlagHerkuenfteAbwarten(int anzahl)
    {
        Wait.Within(() => fenster.FindAllById("Runden.VorschlagHerkunft").Count == anzahl, Wait.DefaultTimeout);
        return [.. fenster.FindAllById("Runden.VorschlagHerkunft").Select(e => e.Name ?? string.Empty)];
    }

    /// <summary>Übernimmt die Option <paramref name="position"/> (ab 0) des Vorschlags der gewählten Runde („Übernehmen“);
    /// ab der zweiten wartet es vorher, bis die Option da ist.</summary>
    public void VorschlagUebernehmen(int position = 0)
    {
        Aufklappen("Runden.UebergaengeBereich");
        if (position == 0)
        {
            fenster.ActivateById("Runden.VorschlagUebernehmen");
            return;
        }
        Wait.Until(() => fenster.FindAllById("Runden.VorschlagUebernehmen").Count > position, Wait.DefaultTimeout,
            $"Option {position + 1} des Vorschlags");
        fenster.FindAllById("Runden.VorschlagUebernehmen")[position].Activate();
    }

    /// <summary>„Selbst anlegen“ am Vorschlag der gewählten Runde: öffnet ein leeres Regelformular (#723).</summary>
    public void VorschlagSelbstAnlegen()
    {
        Aufklappen("Runden.UebergaengeBereich");
        fenster.ActivateById("Runden.VorschlagSelbstAnlegen");
    }

    /// <summary>Die im offenen Regelformular gewählte Quellrunde; leer, wenn keine gewählt ist (#723).</summary>
    public string RegelQuelle =>
        fenster.FindById("Runden.RegelQuelle").AsComboBox().SelectedItem?.DisplayedTexts().FirstOrDefault() ?? string.Empty;

    /// <summary>Verwirft die ungespeicherten Änderungen des Reiters („Abbrechen“) und wartet, bis Speichern wieder gesperrt ist.</summary>
    public void Abbrechen()
    {
        fenster.ActivateById("Befehlsleiste.Abbrechen");
        Wait.Until(() => !SpeichernFreigegeben, Wait.DefaultTimeout, "Änderungen verworfen");
        hauptfenster.WarteBisRuhig();
    }

    /// <summary>Ob der Ribbon-Knopf „Vorschläge übernehmen“ freigegeben ist, sobald er <paramref name="erwartet"/> ist.</summary>
    public bool VorschlaegeUebernehmenFreigabeAbwarten(bool erwartet)
    {
        Wait.Within(() => fenster.FindById("Befehlsleiste.VorschlaegeUebernehmen").IsEnabled == erwartet, Wait.DefaultTimeout);
        return fenster.FindById("Befehlsleiste.VorschlaegeUebernehmen").IsEnabled;
    }

    /// <summary>Ribbon „Vorschläge übernehmen“: alle eindeutigen Vorschläge auf einmal.</summary>
    public void AlleVorschlaegeUebernehmen() => fenster.ActivateById("Befehlsleiste.VorschlaegeUebernehmen");

    /// <summary>Wartet, bis das Formular die Runde <paramref name="runde"/> zeigt, und liefert den gezeigten Namen.</summary>
    public string GezeigteRundeAbwarten(string runde)
    {
        Wait.Within(() => Name == runde, Wait.DefaultTimeout);
        return Name;
    }

    /// <summary>Hängt eine neue Runde an und füllt sie aus. Die Rundenart kommt zuerst, weil sie bestimmt, welche
    /// Felder das Formular zeigt (Gruppenanzahl nur bei Gruppenphase).</summary>
    public void Anlegen(string name, string rundenart, int eingang, int ausgang, int? gruppen = null)
    {
        int vorher = Rundennamen.Count;
        fenster.ActivateById("Befehlsleiste.Neu");
        Wait.Until(() => Rundennamen.Count == vorher + 1, Wait.DefaultTimeout, "neue Runde in der Liste");
        Ausfuellen(name, rundenart, eingang, ausgang, gruppen);
    }

    public void Ausfuellen(string name, string rundenart, int eingang, int ausgang, int? gruppen = null)
    {
        fenster.FindById("Runden.Rundenart").AsComboBox().SelectItem(rundenart);
        WertSetzen("Eingang", eingang.ToString());
        WertSetzen("Ausgang", ausgang.ToString());
        if (gruppen is { } anzahl) WertSetzen("Gruppen", anzahl.ToString());
        Umbenennen(name);
    }

    public void Umbenennen(string name)
    {
        WertSetzen("Name", name);
        Wait.Until(() => Rundennamen.Contains(name), Wait.DefaultTimeout, $"Runde '{name}' in der Liste");
    }

    public void AusgangSetzen(int ausgang) => WertSetzen("Ausgang", ausgang.ToString());

    /// <summary>Wählt die Rundenart der gezeigten Runde, ohne die übrigen Felder anzufassen.</summary>
    public void RundenartWaehlen(string rundenart) =>
        fenster.FindById("Runden.Rundenart").AsComboBox().SelectItem(rundenart);

    /// <summary>Angezeigte Spielbedeutung der gezeigten Runde (#668), z. B. „normal“.</summary>
    public string Spielbedeutung =>
        fenster.FindById("Runden.Spielbedeutung").AsComboBox().SelectedItem?.DisplayedTexts().FirstOrDefault() ?? string.Empty;

    /// <summary>Wartet, bis die Spielbedeutung <paramref name="erwartet"/> anzeigt, und liefert die angezeigte.</summary>
    public string SpielbedeutungAbwarten(string erwartet)
    {
        Wait.Within(() => Spielbedeutung == erwartet, Wait.DefaultTimeout);
        return Spielbedeutung;
    }

    /// <summary>Angezeigtes Regelwerk der gezeigten Runde (#624), z. B. „— Turnierstandard —“.</summary>
    public string Regelwerk =>
        fenster.FindById("Runden.Regelwerk").AsComboBox().SelectedItem?.DisplayedTexts().FirstOrDefault() ?? string.Empty;

    /// <summary>Wartet, bis das Regelwerk <paramref name="erwartet"/> anzeigt, und liefert das angezeigte.</summary>
    public string RegelwerkAbwarten(string erwartet)
    {
        Wait.Within(() => Regelwerk == erwartet, Wait.DefaultTimeout);
        return Regelwerk;
    }

    public void RegelwerkWaehlen(string regelwerk) =>
        fenster.FindById("Runden.Regelwerk").AsComboBox().SelectItem(regelwerk);

    /// <summary>Die Einträge, die die Regelwerk-Auswahl der gezeigten Runde anbietet.</summary>
    public IReadOnlyList<string> RegelwerkAngebot()
    {
        var auswahl = fenster.FindById("Runden.Regelwerk").AsComboBox();
        auswahl.Expand();
        try
        {
            return auswahl.ReadAllItems(i => i.DisplayedTexts().FirstOrDefault());
        }
        finally
        {
            auswahl.Collapse();
        }
    }

    /// <summary>Die Einträge, die die Auswahl der Standard-Rangliste der gezeigten Runde anbietet (#729).</summary>
    public IReadOnlyList<string> StandardRanglistenAngebot()
    {
        // Die Auswahl liegt im aufklappbaren Bereich „Auslosung“.
        Aufklappen("Runden.AuslosungBereich");
        var auswahl = fenster.FindById("Runden.StandardRangliste").AsComboBox();
        auswahl.Expand();
        try
        {
            return auswahl.ReadAllItems(i => i.DisplayedTexts().FirstOrDefault());
        }
        finally
        {
            auswahl.Collapse();
        }
    }

    // ── Topfregel (#577) ──────────────────────────────────────────────────────

    /// <summary>Klappt den Bereich „Auslosung“ auf, in dem Standard-Rangliste und Topfregel liegen.</summary>
    public void AuslosungBereichOeffnen() => Aufklappen("Runden.AuslosungBereich");

    /// <summary>Ob die Auswahl der Topfregel freigegeben ist (gesperrt ohne Standard-Rangliste).</summary>
    public bool TopfregelFreigegeben => fenster.FindById("Runden.Topfregel").IsEnabled;

    /// <summary>Angezeigte Topfregel der gezeigten Runde.</summary>
    public string Topfregel =>
        fenster.FindById("Runden.Topfregel").AsComboBox().SelectedItem?.DisplayedTexts().FirstOrDefault() ?? string.Empty;

    public void TopfregelWaehlen(string topfregel) =>
        fenster.FindById("Runden.Topfregel").AsComboBox().SelectItem(topfregel);

    public void StandardRanglisteWaehlen(string anzeige) =>
        fenster.FindById("Runden.StandardRangliste").AsComboBox().SelectItem(anzeige);

    public void LaenderRanglisteWaehlen(string anzeige) =>
        fenster.FindById("Runden.LaenderRangliste").AsComboBox().SelectItem(anzeige);

    public void MeisterAnzahlSetzen(int anzahl) => WertSetzen("MeisterTopLaenderAnzahl", anzahl.ToString());

    /// <summary>Ob Länder-Rangliste und Anzahl der Top-Länder im Formular stehen (nur bei der dritten Topfregel).</summary>
    public bool MeisterRegelSichtbar => fenster.TryFindById("Runden.LaenderRangliste") is not null;

    public void SpielbedeutungWaehlen(string spielbedeutung) =>
        fenster.FindById("Runden.Spielbedeutung").AsComboBox().SelectItem(spielbedeutung);

    // ── Punkteübernahme (#355, #719) ─────────────────────────────────────────

    /// <summary>Ob „Punkteübernahme“ im Formular der gezeigten Runde steht (nur bei Runden mit Tabelle, die aus genau
    /// einer Runde mit Tabelle gespeist werden – sonst ist die Zeile ausgeblendet).</summary>
    public bool PunkteuebernahmeSichtbar => fenster.TryFindById("Runden.Punkteuebernahme") is not null;

    /// <summary>Wartet, bis die Auswahl „Punkteübernahme“ <paramref name="sichtbar"/> ist, und liefert, ob sie es ist.</summary>
    public bool PunkteuebernahmeSichtbarAbwarten(bool sichtbar)
    {
        Wait.Within(() => PunkteuebernahmeSichtbar == sichtbar, Wait.DefaultTimeout);
        return PunkteuebernahmeSichtbar;
    }

    /// <summary>Angezeigter Modus der Punkteübernahme, z. B. „alle Punkte“; leer, solange die Auswahl fehlt.</summary>
    public string Punkteuebernahme =>
        fenster.TryFindById("Runden.Punkteuebernahme")?.AsComboBox().SelectedItem?.DisplayedTexts().FirstOrDefault()
        ?? string.Empty;

    /// <summary>Wartet, bis die Punkteübernahme <paramref name="erwartet"/> anzeigt, und liefert die angezeigte. Nach dem
    /// Laden einer Runde steht der Modus erst einen Augenblick später da (#355: dort wurde er auf „keine“ zurückgesetzt).</summary>
    public string PunkteuebernahmeAbwarten(string erwartet)
    {
        Wait.Within(() => Punkteuebernahme == erwartet, Wait.DefaultTimeout);
        return Punkteuebernahme;
    }

    public void PunkteuebernahmeWaehlen(string modus) =>
        fenster.FindById("Runden.Punkteuebernahme").AsComboBox().SelectItem(modus);

    /// <summary>„Anzahl Spieltage“ einer Runde „Schweizer System“ – ausdrücklich gesetzt, damit ein Test nicht vom
    /// Vorschlag des Formulars abhängt.</summary>
    public void SpieltageSetzen(int spieltage) => WertSetzen("AnzahlSpieltage", spieltage.ToString());

    /// <summary>Wählt die Runde in der Liste und wartet, bis das Formular sie zeigt.</summary>
    public void Auswaehlen(string name)
    {
        fenster.FindById("Runden.Liste")
            .ReadAllItems(e => e.TextOf("Runden.ListeName") == name ? e : null)
            .Single()
            .Activate();
        Wait.Until(() => fenster.TryFindById("Runden.Name") is not null && Name == name, Wait.DefaultTimeout,
            $"Formular zeigt Runde '{name}'");
    }

    /// <summary>Entfernt die gewählte Runde (ohne Rückfrage – erst „Speichern“ schreibt es).</summary>
    public void Entfernen(string name)
    {
        Auswaehlen(name);
        fenster.ActivateById("Befehlsleiste.Loeschen");
        Wait.Until(() => !Rundennamen.Contains(name), Wait.DefaultTimeout, $"Runde '{name}' entfernt");
    }

    /// <summary>Legt bei der gewählten Runde eine ausgehende Übergangsregel nach <paramref name="ziel"/> an. Die Zeilen
    /// der Regel füllt die App aus der Quellrunde vor: bei einer Gruppenphase je Gruppe die Plätze bis Ausgang ÷
    /// Gruppen, bei einer K.-o.-Runde je Spiel der Sieger.</summary>
    public void AusgehendeRegelAnlegen(string ziel)
    {
        AusgehendeRegelOeffnen(ziel);
        RegelSchliessen();
    }

    /// <summary>Wie <see cref="AusgehendeRegelAnlegen"/>, lässt das Regelformular aber offen.</summary>
    public void AusgehendeRegelOeffnen(string ziel)
    {
        Aufklappen("Runden.UebergaengeBereich");
        fenster.ActivateById("Runden.NeueAusgehendeRegel");
        fenster.FindById("Runden.RegelZiel").AsComboBox().SelectItem(ziel);
    }

    public void RegelSchliessen()
    {
        fenster.ActivateById("Runden.RegelSchliessen");
        Wait.Until(() => fenster.TryFindById("Runden.RegelZiel") is null, Wait.DefaultTimeout, "Regelformular geschlossen");
    }

    /// <summary>Ob das Regelformular offen ist, sobald es aufgeht.</summary>
    public bool RegelformularOffenAbwarten() =>
        Wait.Within(() => fenster.TryFindById("Runden.RegelZiel") is not null, Wait.DefaultTimeout);

    /// <summary>Setzt „Platz bis“ in Zeile <paramref name="zeile"/> der offenen Regel. Die Regelfelder übernehmen ihren
    /// Wert erst beim Verlassen – darum hinein und danach wieder hinaus (ins Namensfeld der Runde).</summary>
    public void RegelPlatzBisSetzen(int zeile, int platz)
    {
        var feld = RegelFeld("PlatzBis", zeile);
        feld.Focus();
        feld.Patterns.Value.Pattern.SetValue(platz.ToString());
        Feld("Name").Focus();
    }

    /// <summary>Wählt die (einzige) ausgehende Regel der gewählten Runde in der Liste und öffnet damit ihr Formular.</summary>
    public void AusgehendeRegelWaehlen()
    {
        Aufklappen("Runden.UebergaengeBereich");
        fenster.ActivateById("Runden.RegelAuswaehlen");
        Wait.Until(() => fenster.TryFindById("Runden.RegelZiel") is not null, Wait.DefaultTimeout, "Regelformular offen");
    }

    /// <summary>Setzt „Platz von“ in Zeile <paramref name="zeile"/> der offenen Regel (wie <see cref="RegelPlatzBisSetzen"/>).</summary>
    public void RegelPlatzVonSetzen(int zeile, int platz)
    {
        var feld = RegelFeld("PlatzVon", zeile);
        feld.Focus();
        feld.Patterns.Value.Pattern.SetValue(platz.ToString());
        Feld("Name").Focus();
    }

    /// <summary>„Platz von“ und „bis“ aller Zeilen der offenen Regel in Reihenfolge, sobald es <paramref name="zeilen"/> sind.</summary>
    public IReadOnlyList<(string Von, string Bis)> RegelPlaetze(int zeilen)
    {
        Wait.Until(() => fenster.FindAllById("Runden.RegelPlatzVon").Count == zeilen, Wait.DefaultTimeout,
            $"{zeilen} Zeilen der Regel");
        return [.. fenster.FindAllById("Runden.RegelPlatzVon").Zip(fenster.FindAllById("Runden.RegelPlatzBis"),
            (von, bis) => (Wert(von), Wert(bis)))];
    }

    // ── Tabellenbereiche (#420) ───────────────────────────────────────────────

    /// <summary>Legt einen Tabellenbereich an („+ Neu“) und füllt Platz von/bis und Bezeichnung der neuen Zeile.</summary>
    public void BereichAnlegen(int von, int bis, string bezeichnung)
    {
        Aufklappen("Runden.BereicheBereich");
        int vorher = fenster.FindAllById("Runden.BereichVon").Count;
        fenster.ActivateById("Runden.BereichNeu");
        Wait.Until(() => fenster.FindAllById("Runden.BereichVon").Count == vorher + 1, Wait.DefaultTimeout, "neue Bereichszeile");
        fenster.FindAllById("Runden.BereichVon")[vorher].Patterns.Value.Pattern.SetValue(von.ToString());
        fenster.FindAllById("Runden.BereichBis")[vorher].Patterns.Value.Pattern.SetValue(bis.ToString());
        fenster.FindAllById("Runden.BereichBezeichnung")[vorher].Patterns.Value.Pattern.SetValue(bezeichnung);
    }

    /// <summary>Die Tabellenbereiche der gewählten Runde (von, bis, Bezeichnung), sobald es <paramref name="anzahl"/> sind.</summary>
    public IReadOnlyList<(string Von, string Bis, string Bezeichnung)> Bereiche(int anzahl)
    {
        Aufklappen("Runden.BereicheBereich");
        Wait.Until(() => fenster.FindAllById("Runden.BereichVon").Count == anzahl, Wait.DefaultTimeout,
            $"{anzahl} Tabellenbereiche");
        var von = fenster.FindAllById("Runden.BereichVon");
        var bis = fenster.FindAllById("Runden.BereichBis");
        var bezeichnung = fenster.FindAllById("Runden.BereichBezeichnung");
        return [.. von.Select((v, i) => (Wert(v), Wert(bis[i]), Wert(bezeichnung[i])))];
    }

    private static string Wert(AutomationElement feld) => feld.Patterns.Value.Pattern.Value.ValueOrDefault ?? string.Empty;

    // ── Topf-Liga: ein Gegner je Topf (#469) ──────────────────────────────────

    /// <summary>Ob „Ein Gegner je Topf“ der gezeigten Topf-Liga angehakt ist.</summary>
    public bool EinGegnerJeTopf
    {
        get
        {
            Aufklappen("Runden.AuslosungBereich");
            return fenster.FindById("Runden.EinGegnerJeTopf").AsCheckBox().IsChecked == true;
        }
    }

    public void EinGegnerJeTopfAnhaken()
    {
        Aufklappen("Runden.AuslosungBereich");
        Anhaken("Runden.EinGegnerJeTopf");
    }

    /// <summary>Hakt bei der gewählten Runde „Paarung fest vorgegeben“ an; das geht erst, wenn eine Übergangsregel in
    /// die Runde führt.</summary>
    public void PaarungFestVorgeben()
    {
        Aufklappen("Runden.AuslosungBereich");
        Anhaken("Runden.PaarungFestVorgegeben");
    }

    /// <summary>Hakt bei der gewählten K.-o.-Runde „Mit Rückspiel“ an, mit <paramref name="auswaertstorregel"/> auch
    /// „Auswärtstorregel aktiv“ (erst mit Rückspiel freigegeben).</summary>
    public void MitRueckspiel(bool auswaertstorregel)
    {
        Anhaken("Runden.MitRueckspiel");
        if (auswaertstorregel) Anhaken("Runden.AuswaertstorRegel");
    }

    private void Anhaken(string id)
    {
        var haken = fenster.FindById(id).AsCheckBox();
        Wait.Until(() => haken.IsEnabled, Wait.DefaultTimeout, $"'{id}' freigegeben");
        if (haken.IsChecked != true) haken.Patterns.Toggle.Pattern.Toggle();
        Wait.Until(() => haken.IsChecked == true, Wait.DefaultTimeout, $"'{id}' angehakt");
    }

    /// <summary>Die Meldungen der Live-Prüfung, sobald eine davon <paramref name="enthaelt"/> enthält – sonst die
    /// tatsächlichen.</summary>
    public IReadOnlyList<string> FehlerAbwarten(string enthaelt)
    {
        Wait.Within(() => Fehler.Any(f => f.Contains(enthaelt, StringComparison.Ordinal)), Wait.DefaultTimeout);
        return Fehler;
    }

    /// <summary>Wartet, bis keine Meldung mehr dasteht, und liefert die verbliebenen.</summary>
    public IReadOnlyList<string> KeineFehlerAbwarten()
    {
        Wait.Within(() => Fehler.Count == 0, Wait.DefaultTimeout);
        return Fehler;
    }

    public bool SpeichernFreigabeAbwarten(bool erwartet)
    {
        Wait.Within(() => SpeichernFreigegeben == erwartet, Wait.DefaultTimeout);
        return SpeichernFreigegeben;
    }

    /// <summary>Speichert Runden und Übergangsregeln und wartet, bis der Reiter neu geladen hat (Speichern wieder
    /// gesperrt). Lehnt die App das Speichern ab, scheitert der Aufruf mit ihrer Meldung – auch wenn sie erst nach dem
    /// Sperren des Knopfs kommt (#703).</summary>
    public void Speichern()
    {
        fenster.ActivateById("Befehlsleiste.Speichern");
        var meldungen = new MeldungsLeiste(fenster, "Runden");
        Wait.Until(() => !SpeichernFreigegeben || meldungen.Speicherfehler.Length > 0, Wait.DefaultTimeout, "Runden gespeichert");
        hauptfenster.WarteBisRuhig();
        meldungen.SpeicherfehlerMelden();
    }

    private void WertSetzen(string feld, string wert) =>
        fenster.FindById($"Runden.{feld}").Patterns.Value.Pattern.SetValue(wert);

    private void Aufklappen(string bereich)
    {
        var expander = fenster.FindById(bereich).Patterns.ExpandCollapse.Pattern;
        if (expander.ExpandCollapseState.Value != ExpandCollapseState.Expanded)
            expander.Expand();
        Wait.Until(() => expander.ExpandCollapseState.Value == ExpandCollapseState.Expanded, Wait.DefaultTimeout,
            $"'{bereich}' aufgeklappt");
    }
}
