using System.Diagnostics;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using Fussballturnierverwaltung.Domain.Enums;
using GuiTest.Framework;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Wegwerf-Messung #746: echte Mausklicks auf vorab bestimmte Punkte – erst der Wechsel, nach einer Pause der Klick
/// auf die Stelle von „Zurücksetzen“. Endet absichtlich rot, damit das App-Log als Beleg hochgeladen wird.</summary>
public sealed class Probe746Tests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private static readonly int[] _pausen = [0, 0, 30, 60, 200];

    [Fact]
    public void Messung()
    {
        List<string> zeilen = [];
        foreach (var art in new[] { "Seite", "Reiter", "Runde" })
            foreach (var pause in _pausen)
            {
                try { zeilen.Add($"{art} {pause} ms: {Durchlauf(art, pause)}"); }
                catch (Exception e) { zeilen.Add($"{art} {pause} ms: FEHLER {e.GetType().Name} {e.Message.Split('\n')[0]}"); }
            }
        Assert.Fail(string.Join(Environment.NewLine, zeilen));
    }

    private string Durchlauf(string art, int pause)
    {
        string name = EindeutigerName();
        app.Aufbau.TurnierVonHand(name, TEAMS, REGELWERK,
            [
                new(GRUPPENPHASE, Rundenart.Gruppenphase, TEAMS, 4, null, GruppenAnzahl: 2),
                new(HALBFINALE, Rundenart.KoRunde, 4, 2, null, EingangUeberUebergangsregeln: true, PaarungFestVorgegeben: true),
                new(FINALE, Rundenart.Finale, 2, 1, null, EingangUeberUebergangsregeln: true, PaarungFestVorgegeben: true),
            ],
            [new(1, 2, 1, 1, 2), new(1, 2, 2, 1, 2), new(2, 3, 1, 1, 1), new(2, 3, 2, 1, 1)]);
        app.Aufbau.VorbelegungAbschliessen(name, HALBFINALE,
            [(KreuzPaarungen[0], KreuzPaarungen[1]), (KreuzPaarungen[2], KreuzPaarungen[3])]);

        // Andere Seite zuerst: die Turnierliste muss das neue Turnier laden
        app.Hauptfenster.RegelwerkeOeffnen();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Kopf().Auswaehlen(name);
        var vorbelegung = turniere.Vorbelegung();
        vorbelegung.RundeWaehlen(HALBFINALE);
        Wait.Until(() => vorbelegung.AbweichungVomAbschluss().Length == 0, Wait.DefaultTimeout, "Halbfinale abgeschlossen");
        Thread.Sleep(500);

        var fenster = app.Fenster;
        var knopf = fenster.FindById("Befehlsleiste.VorbelegungZuruecksetzen");
        int linksVorher = knopf.BoundingRectangle.Left;
        Action wechseln = art switch
        {
            "Seite" => Ausloesen(fenster.FindById(Seiten.Bereich.Turnierdurchfuehrung.AutomationId)),
            "Reiter" => Waehlen(fenster.FindByName("Runden", ControlType.TabItem)),
            _ => Waehlen(fenster.FindById("Vorbelegung.Runden")
                .ReadAllItems(e => e.TextOf("Vorbelegung.RundenName") == FINALE ? e : null).Single()),
        };
        var ausloesen = knopf.Patterns.Invoke.Pattern;

        var uhr = Stopwatch.StartNew();
        wechseln();
        long wechsel = uhr.ElapsedMilliseconds;
        Thread.Sleep(pause);
        string ergebnis = "ausgelöst";
        try { ausloesen.Invoke(); }
        catch (Exception e) { ergebnis = $"nicht auslösbar ({e.GetType().Name})"; }
        long klick = uhr.ElapsedMilliseconds;
        string links = "";
        try { links = $", Knopf links vorher {linksVorher}, nachher {knopf.BoundingRectangle.Left}"; }
        catch (Exception) { links = ", Knopf danach weg"; }
        Thread.Sleep(1500);
        app.Hauptfenster.WarteBisRuhig();

        // Ist das Halbfinale in der Datenbank noch vorbelegt? Neu öffnen und nachsehen
        app.Hauptfenster.RegelwerkeOeffnen();
        var danach = app.Hauptfenster.TurniereOeffnen().Vorbelegung();
        danach.RundeWaehlen(HALBFINALE);
        Thread.Sleep(500);
        string stand = danach.AbweichungVomAbschluss().Length == 0 ? "unverändert" : "HALBFINALE ZURÜCKGESETZT";
        return $"Abstand {klick - wechsel} ms, {ergebnis}{links}, {stand} ({name})";
    }

    private static Action Ausloesen(AutomationElement element)
    {
        var muster = element.Patterns.Invoke.Pattern;
        return () => muster.Invoke();
    }

    private static Action Waehlen(AutomationElement element)
    {
        var muster = element.Patterns.SelectionItem.Pattern;
        return () => muster.Select();
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
