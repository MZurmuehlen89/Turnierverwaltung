using System.Diagnostics;
using Fussballturnierverwaltung.GuiTests.Seiten;
using FlaUI.Core.AutomationElements;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Spike #789, Frage c) (Wegwerf-Code, nie auf main): dieselben Schritte wie die Web-Messung in WinUI, gegen
/// die Spike-Datenbank. Zwei Werte je Schritt: von außen (UIA, mit Abfrage-Aufwand und der Ruhezeit von WarteBisRuhig)
/// und von innen (App-Log „Spike-Messung: Laden bis Leerlauf“). Ergebnis in SPIKE_DATENPFAD/messung.txt.</summary>
public sealed class SpikeWinUiMessungTests
{
    private const string VERBINDUNG = "Host=localhost;Port=5432;Database=turnierverwaltung_spike789;Username=turnierverwaltung";
    private static readonly string _datenpfad = Environment.GetEnvironmentVariable("SPIKE_DATENPFAD") ?? Path.GetTempPath();
    private static string Ausgabe => Path.Combine(_datenpfad, "messung.txt");

    [Fact]
    public void WinUi_Messen()
    {
        using var sitzung = AppSession.Launch(new AppLaunchOptions(GuiTestUmgebung.AppPfad)
        {
            StartupTimeout = TimeSpan.FromMinutes(2),
            Environment = new Dictionary<string, string>
            {
                ["ConnectionStrings__Standard"] = VERBINDUNG,
                ["TURNIERVERWALTUNG_DATENPFAD"] = _datenpfad,
            },
        });
        var haupt = new Hauptfenster(sitzung.MainWindow);
        var fenster = sitzung.MainWindow;

        for (int lauf = 1; lauf <= 3; lauf++)
        {
            Melden($"── Lauf {lauf}");
            // Liga mit 380 Spielen
            haupt.TurniereOeffnen().Kopf().Auswaehlen("Spike Liga 380");
            haupt.WarteBisRuhig();
            var uhr = Stopwatch.StartNew();
            var turnier = haupt.TurnierdurchfuehrungOeffnen();
            Melden("Seite Turnierdurchführung öffnen (Liga gewählt)", uhr);
            uhr.Restart();
            turnier.Spielplan();
            Melden("Reiter Spielplan", uhr);
            uhr.Restart();
            ErsteRundeWaehlen(fenster, haupt);
            Melden("Runde Saison öffnen", uhr);
            uhr.Restart();
            fenster.FindById("Spielplan.Spieltag").AsComboBox().SelectItem("Alle Spieltage");
            haupt.WarteBisRuhig();
            Melden("Alle Spieltage (380 Zeilen)", uhr);

            fenster.FindById("Spielplan.Spieltag").AsComboBox().SelectItem("38. Spieltag");
            haupt.WarteBisRuhig();
            var zeilen = fenster.FindById("Spielplan.Spiele").ReadAllItems(z => z.TryFindById("Spiel.Heim") is null ? null : z);
            foreach (var i in new[] { 1, 3, 5, 7, 9 })
            {
                var zeile = zeilen[i];
                uhr.Restart();
                zeile.Patterns.SelectionItem.Pattern.Select();
                Wait.Until(() => zeile.Patterns.SelectionItem.Pattern.IsSelected.Value && fenster.TryFindById("Ergebnis.HeimTore") is not null,
                    Wait.DefaultTimeout, "Spiel gewählt");
                Melden($"Spiel wählen (Zeile {i}, nur UIA bis Leiste da)", uhr);
            }

            // Pokal mit 64 Teams: Gesamtübersicht des Turnierbaums
            haupt.TurniereOeffnen().Kopf().Auswaehlen("Spike Pokal 64 b");
            haupt.WarteBisRuhig();
            turnier = haupt.TurnierdurchfuehrungOeffnen();
            turnier.Spielplan();
            ErsteRundeWaehlen(fenster, haupt);
            uhr.Restart();
            fenster.ActivateById("TurnierBaum.Gesamtuebersicht");
            Wait.Until(() => fenster.FindAllById("TurnierBaum.Karte").Count >= 63, Wait.DefaultTimeout, "63 Karten");
            Melden("Gesamtübersicht Turnierbaum (63 Karten, UIA zählt mit)", uhr);
            fenster.ActivateById("TurnierBaum.Rundenweise");
            haupt.WarteBisRuhig();
        }
        Melden($"Arbeitssatz der App: {Process.GetProcessById(sitzung.ProcessId).WorkingSet64 / 1024 / 1024} MB");
    }

    private static void ErsteRundeWaehlen(Window fenster, Hauptfenster haupt)
    {
        fenster.FindById("Spielplan.Runden").FindAllChildren(c => c.ByControlType(FlaUI.Core.Definitions.ControlType.ListItem))[0].Activate();
        haupt.WarteBisRuhig();
    }

    private static void Melden(string text, Stopwatch? uhr = null) =>
        File.AppendAllText(Ausgabe, $"{DateTime.Now:HH:mm:ss.fff} {text}{(uhr is null ? "" : $": {uhr.ElapsedMilliseconds} ms")}{Environment.NewLine}");
}
