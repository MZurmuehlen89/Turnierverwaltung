using FlaUI.Core.AutomationElements;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Seitenobjekt des Hauptfensters: Navigation, Seitentitel und Ladezustand. Kennt die AutomationIds aus
/// <c>MainWindow.xaml</c> (#521), damit die Tests fachlich lesbar bleiben.</summary>
public sealed class Hauptfenster(Window fenster)
{
    private const string BEFEHLSLEISTE = "Hauptfenster.Befehlsleiste";
    private const string BEREIT = "Bereit";

    /// <summary>Wie lange ein Vorgang der App höchstens dauern darf (auch für Seiten, die auf ein Ergebnis warten).</summary>
    public static readonly TimeSpan Ladezeit = TimeSpan.FromSeconds(30);

    // Zwischen zwei Ladeschritten kann der Zustand kurz auf „Bereit“ springen
    private static readonly TimeSpan _ruhezeit = TimeSpan.FromMilliseconds(300);

    /// <summary>Titel der aktuellen Seite – als Name der Befehlsleiste, weil der sichtbare Titel auf Seiten ohne
    /// Ribbon-Bereich ausgeblendet ist und dann im UIA-Baum fehlt.</summary>
    public Window Fenster => fenster;
    public string Seitentitel => Befehlsleiste.NameOrEmpty();

    public string Ladezustand => Befehlsleiste.ItemStatus();

    public IReadOnlyList<Dialog> OffeneDialoge => Dialog.FindOpen(fenster);

    /// <summary>Die Menüeinträge, die als Eintrag der offenen Seite markiert sind (UIA-ItemStatus „Aktiv“, #269).</summary>
    public IReadOnlyList<Bereich> AktiveMenueeintraege =>
        [.. Bereich.Alle.Where(b => fenster.FindById(b.AutomationId).ItemStatus() == "Aktiv")];

    private AutomationElement Befehlsleiste => fenster.FindById(BEFEHLSLEISTE);

    /// <summary>Schließt offene Rückfragen und verwirft ungespeicherte Änderungen der Seite. Für das Aufräumen nach
    /// einem fehlgeschlagenen Test: Sonst hält die Rückfrage „Ungespeicherte Änderungen“ beim nächsten Seitenwechsel
    /// jeden folgenden Test der Klasse auf (#535).</summary>
    public void Aufraeumen()
    {
        foreach (var dialog in OffeneDialoge)
            dialog.Close();
        Wait.Until(() => OffeneDialoge.Count == 0, Wait.DefaultTimeout, "Rückfragen geschlossen");
        if (fenster.TryFindById("Befehlsleiste.Abbrechen") is { IsEnabled: true } abbrechen)
            abbrechen.Activate();
        WarteBisRuhig();
    }

    /// <summary>Wartet auf die Rückfrage „Ungespeicherte Änderungen“ und beantwortet sie mit „Abbrechen“.</summary>
    public void UngespeichertAbbrechen()
    {
        Dialog.WaitFor(fenster, "Ungespeicherte Änderungen").Close();
        Wait.Until(() => OffeneDialoge.Count == 0, Wait.DefaultTimeout, "Rückfrage geschlossen");
        WarteBisRuhig();
    }

    public void Oeffnen(Bereich bereich)
    {
        fenster.ActivateById(bereich.AutomationId);
        WarteBisGeladen(bereich.Titel);
    }

    public MannschaftenSeite MannschaftenOeffnen()
    {
        Oeffnen(Bereich.Mannschaften);
        return new MannschaftenSeite(fenster, this);
    }

    public LaenderUndVerbaendeSeite LaenderUndVerbaendeOeffnen()
    {
        Oeffnen(Bereich.LaenderUndVerbaende);
        return new LaenderUndVerbaendeSeite(fenster, this);
    }

    public RegelwerkeSeite RegelwerkeOeffnen()
    {
        Oeffnen(Bereich.Regelwerke);
        return new RegelwerkeSeite(fenster, this);
    }

    public RanglistenSeite RanglistenOeffnen()
    {
        Oeffnen(Bereich.Ranglisten);
        return new RanglistenSeite(fenster, this);
    }

    public TurnierlisteSeite TurniereOeffnen()
    {
        Oeffnen(Bereich.Turniere);
        return new TurnierlisteSeite(fenster, this);
    }

    public TurnierdurchfuehrungSeite TurnierdurchfuehrungOeffnen()
    {
        Oeffnen(Bereich.Turnierdurchfuehrung);
        return new TurnierdurchfuehrungSeite(fenster, this);
    }

    /// <summary>Öffnet die Turnierdurchführung und prüft, dass sie das Turnier <paramref name="name"/> zeigt (das
    /// zuletzt bearbeitete).</summary>
    public TurnierdurchfuehrungSeite TurnierdurchfuehrungOeffnen(string name)
    {
        var turnier = TurnierdurchfuehrungOeffnen();
        if (turnier.GewaehltesTurnier != name)
            throw new InvalidOperationException(
                $"Turnierdurchführung zeigt „{turnier.GewaehltesTurnier}“ statt des neuen Turniers „{name}“.");
        return turnier;
    }

    /// <summary>Legt aus <paramref name="vorlage"/> ein Turnier unter eindeutigem Namen an und öffnet es in der
    /// Turnierdurchführung.</summary>
    public TurnierdurchfuehrungSeite TurnierAusVorlageAnlegen(string vorlage, string variante) =>
        TurnierdurchfuehrungOeffnen(TurnierAusVorlageErstellen(vorlage, variante));

    /// <summary>Legt aus <paramref name="vorlage"/> ein Turnier unter eindeutigem Namen an und liefert den Namen —
    /// für Szenarien, die das Turnier vor dem Öffnen in der Datenbank anpassen.</summary>
    public string TurnierAusVorlageErstellen(string vorlage, string variante)
    {
        string name = $"GuiTest {Guid.NewGuid().ToString("N")[..8]}";
        TurniereOeffnen().AusVorlageErstellen(vorlage, variante, "2027", name);
        return name;
    }

    /// <summary>Öffnet die Turnierdurchführung für ein Turnier, das neben der App angelegt wurde (#780): Die App kennt es
    /// nicht als gewähltes, es wird erst in der Turnierliste gewählt.</summary>
    public TurnierdurchfuehrungSeite TurnierdurchfuehrungOeffnenFuer(string name)
    {
        TurniereOeffnen().Kopf().Auswaehlen(name);
        // Ohne Warten: Der Turnierwechsel lädt die Reiter noch, der Seitenwechsel wartet selbst darauf (#850)
        return TurnierdurchfuehrungOeffnen(name);
    }

    /// <summary>Öffnet die Seite und liefert das Fenster für <see cref="BenutzerSeite"/>.</summary>
    public Window BenutzerOeffnen()
    {
        Oeffnen(Bereich.Benutzer);
        return fenster;
    }

    /// <summary>Öffnet die Seite und liefert die Titel der Einträge, neueste zuerst.</summary>
    public IReadOnlyList<string> AnmeldeprotokollTitel()
    {
        Oeffnen(Bereich.Anmeldeprotokoll);
        return [.. fenster.FindAllById("Anmeldeprotokoll.ListeTitel").Select(e => e.NameOrEmpty())];
    }

    public EinzelspielSeite EinzelspielSimulationOeffnen()
    {
        Oeffnen(Bereich.EinzelspielSimulation);
        return new EinzelspielSeite(fenster);
    }

    public ImportExportSeite ImportExportOeffnen()
    {
        Oeffnen(Bereich.ImportExport);
        return new ImportExportSeite(fenster);
    }

    public DatenbankwartungSeite DatenbankwartungOeffnen()
    {
        Oeffnen(Bereich.Datenbankwartung);
        return new DatenbankwartungSeite(fenster);
    }

    /// <summary>Geladen heißt: Der erwartete Seitentitel steht da und kein Vorgang läuft mehr – und zwar für eine
    /// kurze Ruhezeit am Stück.</summary>
    public void WarteBisGeladen(string seitentitel) =>
        Wait.UntilStable(
            () => Seitentitel == seitentitel && Ladezustand == BEREIT,
            _ruhezeit,
            Ladezeit,
            $"Seite '{seitentitel}' geladen (Seitentitel und Ladezustand '{BEREIT}')");

    /// <summary>Wartet, bis nach einer Aktion innerhalb einer Seite kein Vorgang mehr läuft.</summary>
    public void WarteBisRuhig() =>
        Wait.UntilStable(() => Ladezustand == BEREIT, _ruhezeit, Ladezeit, $"Ladezustand '{BEREIT}'");
}
