using Bunit;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Fussballturnierverwaltung.Web.Components.Formular;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#798 K3: die Tabelle mit Mehrfachmarkierung (ARIA-Grid) – Klick, Strg+Klick, Umschalt+Klick, Tastatur, Ziehen
/// und die Übernahme einer Markierung von außen. Die Reihenfolge ändert das ViewModel (<c>RanglistenEintraegeViewModelTests</c>).</summary>
public class MarkierListeTests
{
    private const string GRID = "[data-testid='Test.Liste']";

    private sealed record Eintrag(string Name);

    private static readonly Eintrag[] _fuenf = [new("A"), new("B"), new("C"), new("D"), new("E")];

    // ── Klick ──────────────────────────────────────────────

    [Fact]
    public void Klick_MarkiertNurDieEineZeile()
    {
        using var kontext = new BunitContext();
        var (liste, gemeldet, _) = Rendern(kontext);

        Zeile(liste, "B").Click();
        Zeile(liste, "D").Click();

        Markierte(liste).Should().Equal("D");
        Namen(gemeldet[^1]).Should().Equal("D");
    }

    [Fact]
    public void StrgKlick_SchaltetEineZeileUm()
    {
        using var kontext = new BunitContext();
        var (liste, gemeldet, _) = Rendern(kontext);

        Zeile(liste, "B").Click();
        Zeile(liste, "D").Click(new MouseEventArgs { CtrlKey = true });
        Markierte(liste).Should().Equal("B", "D");

        Zeile(liste, "B").Click(new MouseEventArgs { CtrlKey = true });

        Markierte(liste).Should().Equal("D");
        Namen(gemeldet[^1]).Should().Equal("D");
    }

    [Fact]
    public void UmschaltKlick_MarkiertVonDerAnkerzeileBisHierher()
    {
        using var kontext = new BunitContext();
        var (liste, _, _) = Rendern(kontext);

        Zeile(liste, "B").Click();
        Zeile(liste, "D").Click(new MouseEventArgs { ShiftKey = true });
        Markierte(liste).Should().Equal("B", "C", "D");

        Zeile(liste, "A").Click(new MouseEventArgs { ShiftKey = true });

        Markierte(liste).Should().Equal("A", "B");
    }

    // ── Tastatur ───────────────────────────────────────────

    [Fact]
    public void Pfeiltasten_WaehlenUm_UndFolgenDemFokus()
    {
        using var kontext = new BunitContext();
        var (liste, _, _) = Rendern(kontext);

        Taste(liste, "ArrowDown");
        Markierte(liste).Should().Equal("A");
        Taste(liste, "ArrowDown");
        Taste(liste, "ArrowDown");

        Markierte(liste).Should().Equal("C");
        liste.Find(GRID).GetAttribute("aria-activedescendant").Should().Be(Zeile(liste, "C").Id);

        Taste(liste, "ArrowUp");
        Markierte(liste).Should().Equal("B");
        Taste(liste, "End");
        Markierte(liste).Should().Equal("E");
        Taste(liste, "ArrowDown");
        Markierte(liste).Should().Equal("E"); // am Ende bleibt es stehen
        Taste(liste, "Home");
        Markierte(liste).Should().Equal("A");
    }

    [Fact]
    public void UmschaltPfeil_ErweitertUndVerkleinertDieMarkierung()
    {
        using var kontext = new BunitContext();
        var (liste, _, _) = Rendern(kontext);
        Zeile(liste, "B").Click();

        Taste(liste, "ArrowDown", umschalt: true);
        Taste(liste, "ArrowDown", umschalt: true);
        Markierte(liste).Should().Equal("B", "C", "D");

        Taste(liste, "ArrowUp", umschalt: true);
        Markierte(liste).Should().Equal("B", "C");
    }

    [Fact]
    public void StrgPfeil_BewegtNurDenFokus_LeertasteSchaltetUm()
    {
        using var kontext = new BunitContext();
        var (liste, _, _) = Rendern(kontext);
        Zeile(liste, "A").Click();

        Taste(liste, "ArrowDown", strg: true);
        Taste(liste, "ArrowDown", strg: true);
        Markierte(liste).Should().Equal("A"); // Strg + Pfeil ändert die Markierung nicht
        Taste(liste, " ");
        Markierte(liste).Should().Equal("A", "C");

        Taste(liste, " ");
        Markierte(liste).Should().Equal("A");
    }

    [Fact]
    public void OhneEintraege_TutDieTastaturNichts()
    {
        using var kontext = new BunitContext();
        var (liste, gemeldet, _) = Rendern(kontext, []);

        Taste(liste, "ArrowDown");

        gemeldet.Should().BeEmpty();
    }

    // ── Markierung von außen ───────────────────────────────

    [Fact]
    public void NeueMarkierungVonAussen_WirdUebernommen_UndSichtbarGemacht()
    {
        using var kontext = new BunitContext();
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;
        var (liste, gemeldet, _) = Rendern(kontext);

        liste.Render(p => p.Add(c => c.Markierte, (IReadOnlyList<Eintrag>)[_fuenf[2], _fuenf[3]]));

        Markierte(liste).Should().Equal("C", "D");
        gemeldet.Should().BeEmpty("die Anforderung kam von außen und geht nicht zurück");
        kontext.JSInterop.Invocations.Should().Contain(i => i.Identifier == "turnierverwaltung.sichtbarMachen");
    }

    [Fact]
    public void VerschwundeneZeilen_FallenAusDerMarkierung_UndWerdenGemeldet()
    {
        using var kontext = new BunitContext();
        var (liste, gemeldet, _) = Rendern(kontext);
        Zeile(liste, "B").Click();
        Zeile(liste, "D").Click(new MouseEventArgs { CtrlKey = true });

        // die Seite reicht die gemeldete Markierung mit der neuen Liste zurück
        liste.Render(p => p.Add(c => c.Eintraege, (IReadOnlyList<Eintrag>)[_fuenf[0], _fuenf[1], _fuenf[4]])
            .Add(c => c.Markierte, gemeldet[^1]));

        Markierte(liste).Should().Equal("B");
        Namen(gemeldet[^1]).Should().Equal("B");
    }

    // ── Ziehen ─────────────────────────────────────────────

    [Fact]
    public void Ziehen_EinerNichtMarkiertenZeile_MarkiertSieZuerstAllein()
    {
        using var kontext = new BunitContext();
        var (liste, gemeldet, gelegt) = Rendern(kontext);
        Zeile(liste, "A").Click();

        Zeile(liste, "C").DragStart();
        Zeile(liste, "E").Drop();

        Namen(gemeldet[^1]).Should().Equal("C");
        gelegt.Should().Equal("E");
    }

    [Fact]
    public void Ziehen_MarkierterZeilen_BehaeltDieMarkierung()
    {
        using var kontext = new BunitContext();
        var (liste, gemeldet, gelegt) = Rendern(kontext);
        Zeile(liste, "A").Click();
        Zeile(liste, "B").Click(new MouseEventArgs { CtrlKey = true });
        var meldungen = gemeldet.Count;

        Zeile(liste, "B").DragStart();
        Zeile(liste, "D").Drop();

        gemeldet.Should().HaveCount(meldungen);
        Markierte(liste).Should().Equal("A", "B");
        gelegt.Should().Equal("D");
    }

    [Fact]
    public void Ablegen_AufEineMarkierteZeile_TutNichts()
    {
        using var kontext = new BunitContext();
        var (liste, _, gelegt) = Rendern(kontext);
        Zeile(liste, "A").Click();
        Zeile(liste, "B").Click(new MouseEventArgs { CtrlKey = true });

        Zeile(liste, "A").DragStart();
        Zeile(liste, "B").Drop();

        gelegt.Should().BeEmpty();
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("ArrowUp")]
    public void KuerzereListe_OhneMarkierung_LaesstDenFokusNichtHinterDemEnde(string taste)
    {
        using var kontext = new BunitContext();
        var (liste, gemeldet, _) = Rendern(kontext);
        Taste(liste, "End", strg: true); // nur der Fokus, nichts markiert

        liste.Render(p => p.Add(c => c.Eintraege, new Eintrag[] { new("X"), new("Y") }));
        Taste(liste, taste);

        Namen(gemeldet[^1]).Should().HaveCount(1);
    }

    // ── Aktivieren und Ziehen in eine andere Liste (#801) ──

    [Fact]
    public void Doppelklick_AktiviertDieZeile()
    {
        using var kontext = new BunitContext();
        var aktiviert = new List<IReadOnlyList<Eintrag>>();
        var liste = Rendern(kontext, p => p.Add(c => c.Aktiviert, (IReadOnlyList<Eintrag> z) => aktiviert.Add(z))).Liste;

        Zeile(liste, "C").Click();
        Zeile(liste, "C").DoubleClick();

        Namen(aktiviert.Single()).Should().Equal("C");
    }

    [Fact]
    public void Eingabetaste_AktiviertAlleMarkierten()
    {
        using var kontext = new BunitContext();
        var aktiviert = new List<IReadOnlyList<Eintrag>>();
        var liste = Rendern(kontext, p => p.Add(c => c.Aktiviert, (IReadOnlyList<Eintrag> z) => aktiviert.Add(z))).Liste;
        Zeile(liste, "B").Click();
        Zeile(liste, "D").Click(new MouseEventArgs { CtrlKey = true });

        Taste(liste, "Enter");

        Namen(aktiviert.Single()).Should().Equal("B", "D");
    }

    [Fact]
    public void Ziehen_MeldetDieMarkiertenUndDasEnde_AblegenAufDerListeMeldetDieSeite()
    {
        using var kontext = new BunitContext();
        var gezogen = new List<IReadOnlyList<Eintrag>>();
        var beendet = 0;
        var abgelegt = 0;
        var liste = Rendern(kontext, p => p
            .Add(c => c.ZiehenBeginnt, (IReadOnlyList<Eintrag> z) => gezogen.Add(z))
            .Add(c => c.ZiehenEndet, () => beendet++)
            .Add(c => c.AufListeGelegt, () => abgelegt++)).Liste;
        Zeile(liste, "A").Click();
        Zeile(liste, "B").Click(new MouseEventArgs { CtrlKey = true });

        Zeile(liste, "B").DragStart();
        liste.Find(GRID).Drop();
        Zeile(liste, "B").DragEnd();

        Namen(gezogen.Single()).Should().Equal("A", "B");
        abgelegt.Should().Be(1);
        beendet.Should().Be(1);
        liste.Find(GRID).HasAttribute("data-ablage").Should().BeTrue("die Liste nimmt Gezogenes an");
    }

    [Fact]
    public void NichtZiehbar_HatKeineZiehbarenZeilen()
    {
        using var kontext = new BunitContext();

        var liste = Rendern(kontext, p => p.Add(c => c.Ziehbar, false)).Liste;

        liste.FindAll("[role='row']").Should().OnlyContain(z => z.GetAttribute("draggable") == "false" && !z.HasAttribute("data-ziehbar"));
    }

    // ── Aufbau ─────────────────────────────────────────────

    [Fact]
    public void Trennband_StehtUeberDerZeile_UndDasGridIstMehrfachwaehlbar()
    {
        using var kontext = new BunitContext();
        var (liste, _, _) = Rendern(kontext);

        liste.Find(GRID).GetAttribute("role").Should().Be("grid");
        liste.Find(GRID).GetAttribute("aria-multiselectable").Should().Be("true");
        liste.FindAll("[role='row']").Should().HaveCount(5);
        Zeile(liste, "C").QuerySelector("[data-testid='Test.Band']")!.TextContent.Should().Be("Abschnitt ab C");
        liste.FindAll("[data-testid='Test.Band']").Should().HaveCount(1);
    }

    // ── Lange Listen (#801 K10) ────────────────────────────

    [Fact]
    public void LangeListeMitZeilenhoehe_BautZeilenFesterHoehe_DieIhrenEintragTreffen()
    {
        using var kontext = new BunitContext();
        var viele = Enumerable.Range(0, 150).Select(i => new Eintrag($"E{i}")).ToArray();
        var (liste, gemeldet, _) = Rendern(kontext, p => p.Add(c => c.Zeilenhoehe, 34), viele, mitTrennband: false);

        liste.Find(GRID).GetAttribute("aria-rowcount").Should().Be("150");
        var zeile = liste.WaitForElement("[role='row'][aria-rowindex='3']");
        zeile.GetAttribute("style").Should().Be("height:34px");
        zeile.Click();

        Namen(gemeldet[^1]).Should().Equal("E2");
    }

    // ── Hilfen ─────────────────────────────────────────────

    private static AngleSharp.Dom.IElement Zeile(IRenderedComponent<MarkierListe<Eintrag>> liste, string name) =>
        liste.FindAll("[role='row']").First(z => z.TextContent.Contains($"«{name}»"));

    private static IReadOnlyList<string> Markierte(IRenderedComponent<MarkierListe<Eintrag>> liste) =>
        [.. liste.FindAll("[role='row'][aria-selected='true']").Select(z => z.QuerySelector(".name")!.TextContent)];

    private static IReadOnlyList<string> Namen(IReadOnlyList<Eintrag> eintraege) => [.. eintraege.Select(e => e.Name)];

    private static void Taste(IRenderedComponent<MarkierListe<Eintrag>> liste, string taste, bool umschalt = false, bool strg = false) =>
        liste.Find(GRID).KeyDown(new KeyboardEventArgs { Key = taste, ShiftKey = umschalt, CtrlKey = strg });

    private static (IRenderedComponent<MarkierListe<Eintrag>> Liste, List<IReadOnlyList<Eintrag>> Gemeldet, List<string> Gelegt) Rendern(
        BunitContext kontext, IReadOnlyList<Eintrag>? eintraege = null) => Rendern(kontext, _ => { }, eintraege);

    private static (IRenderedComponent<MarkierListe<Eintrag>> Liste, List<IReadOnlyList<Eintrag>> Gemeldet, List<string> Gelegt) Rendern(
        BunitContext kontext, Action<ComponentParameterCollectionBuilder<MarkierListe<Eintrag>>> weitere,
        IReadOnlyList<Eintrag>? eintraege = null, bool mitTrennband = true)
    {
        kontext.JSInterop.Mode = JSRuntimeMode.Loose;
        var gemeldet = new List<IReadOnlyList<Eintrag>>();
        var gelegt = new List<string>();
        var liste = kontext.Render<MarkierListe<Eintrag>>(p =>
        {
            p.Add(c => c.Kennung, "Test.Liste").Add(c => c.Bezeichnung, "Einträge")
            .Add(c => c.Eintraege, eintraege ?? _fuenf)
            .Add(c => c.Zeile, e => $"<span class='name'>{e.Name}</span><span hidden>«{e.Name}»</span>")
            .Add(c => c.TrennbandKennung, "Test.Band")
            .Add(c => c.MarkierteChanged, (IReadOnlyList<Eintrag> m) => gemeldet.Add(m))
            .Add(c => c.AufZeileGelegt, (Eintrag e) => gelegt.Add(e.Name));
            if (mitTrennband) p.Add(c => c.Trennband, e => e.Name == "C" ? "Abschnitt ab C" : null);
            weitere(p);
        });
        return (liste, gemeldet, gelegt);
    }
}
