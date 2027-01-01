using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Exceptions;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests.Seiten;

/// <summary>Reiter „Vorbelegung“ der Turnierliste: die Paarungen einer Runde mit fest vorgegebener Paarung von Hand
/// setzen. Ziehen per Maus lässt sich über UIA nicht verlässlich auslösen; die App setzt ein Team auch per Doppelklick
/// in den nächsten freien Platz und entfernt es per Rechtsklick-Menü – beides geht mit echten Mausklicks.</summary>
public sealed class VorbelegungReiter(Window fenster, Hauptfenster hauptfenster)
{
    /// <summary>So zeigt die App einen freien Platz.</summary>
    public const string FREI = "…";

    /// <summary>Die Plätze in Anzeigereihenfolge, im K.-o.-Modus je Paarung Heim und Auswärts.</summary>
    public IReadOnlyList<string> Plaetze => [.. fenster.FindAllById("Vorbelegung.Platz").Select(p => p.NameOrEmpty())];

    /// <summary>Wartet, bis die Plätze <paramref name="erwartet"/> zeigen, und liefert genau diesen Stand; nach Ablauf den
    /// zuletzt gelesenen. UIA lieferte nach einem Zug einmal keinen einzigen Platz, obwohl die App sie zeigte (#869).</summary>
    public IReadOnlyList<string> PlaetzeAbwarten(IEnumerable<string> erwartet) =>
        Wait.UntilExpected(() => Plaetze, plaetze => plaetze.SequenceEqual(erwartet), Wait.DefaultTimeout);

    public IReadOnlyList<string> Verfuegbar =>
        fenster.FindById("Vorbelegung.Verfuegbar").ReadAllItems(e => e.TextOf("Vorbelegung.TeilnehmerName"));

    private const string KNOPF_AKTIV = "aktiv";

    private bool Abgeschlossen => ZuruecksetzenKnopf() == KNOPF_AKTIV;

    private string Fehlermeldung => fenster.TryFindById("Vorbelegung.Fehlermeldung")?.NameOrEmpty() ?? string.Empty;

    /// <summary>Leer, wenn die Runde als abgeschlossen angezeigt wird („Zurücksetzen“ ist aktiv). Sonst, was stattdessen
    /// dasteht: ob der Knopf fehlt oder gesperrt ist, die gewählte Runde und die Plätze. Wartet bewusst nicht, damit der
    /// Wackler aus #733 sichtbar bleibt, bis seine Ursache belegt ist. Den Knopf liest es zuerst und nur einmal; Runde
    /// und Plätze danach können schon einen neueren Stand zeigen.</summary>
    public string AbweichungVomAbschluss()
    {
        // Die Ausnahme erst hier abfangen: In ZuruecksetzenKnopf hielte das Warten in Zuruecksetzen() sie für „nicht abgeschlossen“
        string knopf = Diagnose.LesenOderGrund(ZuruecksetzenKnopf);
        return knopf == KNOPF_AKTIV
            ? string.Empty
            : $"Knopf „Zurücksetzen“: {knopf}; danach gelesen: gewählte Runde: {Diagnose.LesenOderGrund(GewaehlteRunde)}; "
              + $"Plätze: {Diagnose.LesenOderGrund(() => string.Join(", ", Plaetze))}";
    }

    private string ZuruecksetzenKnopf() =>
        fenster.TryFindById("Befehlsleiste.VorbelegungZuruecksetzen") switch
        {
            null => "fehlt",
            { IsEnabled: true } => KNOPF_AKTIV,
            _ => "gesperrt",
        };

    private string GewaehlteRunde() =>
        fenster.TryFindById("Vorbelegung.Runden") is { } runden
            ? string.Join(", ", runden.ReadAllItems(e =>
                e.Patterns.SelectionItem.Pattern.IsSelected.Value ? e.TextOf("Vorbelegung.RundenName") : null))
            : "Rundenliste fehlt";

    /// <summary>Wählt die Runde und wartet, bis ihre Plätze dastehen.</summary>
    public void RundeWaehlen(string runde)
    {
        fenster.FindById("Vorbelegung.Runden")
            .ReadAllItems(e => e.TextOf("Vorbelegung.RundenName") == runde ? e : null)
            .Single()
            .Activate();
        hauptfenster.WarteBisRuhig();
        Wait.Until(() => Plaetze.Count > 0, Wait.DefaultTimeout, $"Plätze der Runde '{runde}'");
    }

    /// <summary>Setzt <paramref name="team"/> per Doppelklick in den nächsten freien Platz.</summary>
    public void Platzieren(string team)
    {
        int belegt = Plaetze.Count(p => p != FREI);
        var eintrag = fenster.FindById("Vorbelegung.Verfuegbar")
            .ReadAllItems(e => e.TextOf("Vorbelegung.TeilnehmerName") == team ? e : null)
            .Single();
        // Der Doppelklick liest das gewählte Element der Liste, darum zuerst wählen
        eintrag.Patterns.SelectionItem.Pattern.Select();
        eintrag.DoubleClick();
        Wait.Until(() => Plaetze.Count(p => p != FREI) == belegt + 1 && Plaetze.Contains(team), Wait.DefaultTimeout,
            $"'{team}' platziert");
    }

    /// <summary>Entfernt <paramref name="team"/> über das Rechtsklick-Menü seines Platzes.</summary>
    public void Entfernen(string team)
    {
        fenster.FindAllById("Vorbelegung.Platz").Single(p => p.NameOrEmpty() == team).RightClick();
        var eintrag = Wait.UntilFound(
            () => fenster.FindFirstDescendant(cf => cf.ByName($"'{team}' entfernen").And(cf.ByControlType(ControlType.MenuItem))),
            Wait.DefaultTimeout, $"Menüpunkt „'{team}' entfernen“");
        eintrag.Activate();
        // Eine leer gelesene Liste heißt nicht, dass das Team entfernt ist (#869)
        Wait.Until(() => Plaetze is { Count: > 0 } plaetze && !plaetze.Contains(team), Wait.DefaultTimeout,
            $"'{team}' entfernt");
    }

    /// <summary>„Paarung abschließen“: speichert die Paarungen und erzeugt den Spielplan der Runde.</summary>
    public void Abschliessen()
    {
        fenster.ActivateById("Befehlsleiste.PaarungAbschliessen");
        Wait.Until(() => Abgeschlossen || Fehlermeldung.Length > 0, Wait.DefaultTimeout, "Paarung abgeschlossen");
        if (Fehlermeldung.Length > 0)
            throw new InvalidOperationException($"Paarung nicht abgeschlossen: {Fehlermeldung}");
        hauptfenster.WarteBisRuhig();
    }

    /// <summary>Wählt <paramref name="runde"/> und löst sofort danach den Knopf „Zurücksetzen“ der zuvor gewählten Runde
    /// aus (#746). Den Knopf holt es vor dem Wechsel: Eine Suche danach dauerte länger, als die Befehlsleiste früher den
    /// alten Stand zeigte. Ist er schon entfernt oder gesperrt, ist das in Ordnung.</summary>
    public void RundeWaehlenUndAltesZuruecksetzenAusloesen(string runde)
    {
        var alterKnopf = fenster.FindById("Befehlsleiste.VorbelegungZuruecksetzen").Patterns.Invoke.Pattern;
        var eintrag = fenster.FindById("Vorbelegung.Runden")
            .ReadAllItems(e => e.TextOf("Vorbelegung.RundenName") == runde ? e : null)
            .Single()
            .Patterns.SelectionItem.Pattern;
        eintrag.Select();
        try { alterKnopf.Invoke(); }
        catch (Exception e) when (e is ElementNotAvailableException or ElementNotEnabledException or COMException)
        {
            // Der Knopf der vorigen Runde ist schon weg oder gesperrt – genau das soll er sein
        }
        hauptfenster.WarteBisRuhig();
    }

    /// <summary>„Zurücksetzen“: verwirft die abgeschlossene Paarung samt Spielplan, alle Plätze sind danach frei.</summary>
    public void Zuruecksetzen()
    {
        fenster.ActivateById("Befehlsleiste.VorbelegungZuruecksetzen");
        Wait.Until(() => !Abgeschlossen && Plaetze.Count > 0 && Plaetze.All(p => p == FREI), Wait.DefaultTimeout,
            "Vorbelegung zurückgesetzt");
        hauptfenster.WarteBisRuhig();
    }
}
