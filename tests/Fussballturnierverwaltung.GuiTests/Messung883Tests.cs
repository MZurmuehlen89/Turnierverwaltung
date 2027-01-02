using System.Diagnostics;
using System.Text;
using FlaUI.Core.AutomationElements;
using Fussballturnierverwaltung.GuiTests.Seiten;
using GuiTest.Framework;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Wegwerf-Messung zu #883: Was liefert UIA in den ersten 1,5 s nach der Auswahl?</summary>
public sealed class Messung883Tests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>
{
    private const string ID = "Einzelspiel.HeimVerband";

    [Fact]
    public void Messen()
    {
        var bericht = new StringBuilder();
        string[] verbaende = ["UEFA", "AFC"];
        for (int i = 0; i < 40; i++)
        {
            // Die ersten 15 Durchgänge öffnen die Seite jedes Mal neu (wie im roten Lauf), danach bleibt sie offen
            if (i < 15) app.Hauptfenster.EinzelspielSimulationOeffnen();
            string ziel = verbaende[i % 2];
            var fenster = app.Hauptfenster.Fenster;
            fenster.FindById(ID).AsComboBox().SelectItem(ziel);
            var uhr = Stopwatch.StartNew();
            string vorher = string.Empty;
            int lesungen = 0;
            while (uhr.ElapsedMilliseconds < 1500)
            {
                long beginn = uhr.ElapsedMilliseconds;
                string stand = Lesen(fenster);
                lesungen++;
                if (stand != vorher) bericht.AppendLine($"#{i} {ziel} {beginn}-{uhr.ElapsedMilliseconds} ms: {stand}");
                vorher = stand;
            }
            bericht.AppendLine($"#{i} Lesungen: {lesungen}");
        }

        Assert.Fail(bericht.ToString());
    }

    private static string Lesen(Window fenster)
    {
        try
        {
            var treffer = fenster.FindAllDescendants(cf => cf.ByAutomationId(ID));
            if (treffer.Length == 0) return "keine ComboBox";
            var box = treffer[0].AsComboBox();
            string zustand = box.Patterns.ExpandCollapse.Pattern.ExpandCollapseState.Value.ToString();
            var eintrag = box.SelectedItem;
            return $"Boxen={treffer.Length} {zustand} " + (eintrag is null
                ? "SelectedItem=null"
                : $"Name='{eintrag.NameOrEmpty()}' Texte=[{string.Join(",", eintrag.DisplayedTexts())}]");
        }
        catch (Exception e)
        {
            return e.GetType().Name + " " + e.Message;
        }
    }
}
