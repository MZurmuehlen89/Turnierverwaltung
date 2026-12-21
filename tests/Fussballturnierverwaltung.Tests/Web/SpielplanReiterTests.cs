using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using static Fussballturnierverwaltung.Tests.Web.SpielplanWebAufbau;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#803 K1 und K6: Reiter „Spielplan“ im Web mit seinen Zuständen, den drei Listen und der Mannschaftsauswahl.
/// Was die Liste zeigt, entscheidet das <see cref="SpielplanViewModel"/> (ViewModel-Tests); hier steht die Ansicht.</summary>
public class SpielplanReiterTests
{
    private const string KOPFZEILE = "[data-testid='Spielplan.Kopfzeile']";
    private const string SPIELTAG = "[data-testid='Spielplan.Spieltag']";
    private const string VORIGER_SPIELTAG = "[data-testid='Spielplan.SpieltagZurueck']";
    private const string NAECHSTER_SPIELTAG = "[data-testid='Spielplan.SpieltagVor']";
    private const string SPIELPLAN_HINWEIS = "Bitte ein Turnier und eine Runde oder eine Mannschaft auswählen.";

    [Fact]
    public async Task OhneTurnier_HinweisStattSpielliste()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = kontext.Services.GetRequiredService<TurnierdurchfuehrungViewModel>();
        await vm.AktivierenAsync();
        var seite = kontext.Render<TurnierdurchfuehrungSeite>(p => p.Add(s => s.ViewModel, vm));

        await seite.AusloesenAsync(REITER, e => e.Click());

        seite.WaitForAssertion(() => seite.Find(HINWEIS).TextContent.Should().Be(SPIELPLAN_HINWEIS));
        seite.FindAll(ZEILEN).Should().BeEmpty();
        seite.FindAll("[data-testid='Auslosung.Liste']").Should().BeEmpty("der Auslosungs-Reiter ist verlassen");
    }

    [Fact]
    public async Task OhneGewaehlteRunde_HinweisStattSpielliste()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SeiteAsync(kontext);

        seite.Find(HINWEIS).TextContent.Should().Be(SPIELPLAN_HINWEIS);
        seite.FindAll(RUNDEN).Select(o => o.TextContent.Trim())
            .Should().Equal(ViewModelTestdaten.GRUPPENPHASE, ViewModelTestdaten.HALBFINALE);
    }

    [Fact]
    public async Task RundeOhneSpiele_NenntDas()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SeiteAsync(kontext);

        await RundeWaehlenAsync(seite, ViewModelTestdaten.HALBFINALE);

        seite.WaitForAssertion(() => seite.Find(HINWEIS).TextContent.Should().Contain("noch keine Spiele"));
        seite.Find(KOPFZEILE).TextContent.Should().Contain("0 Spiel(e)");
    }

    [Fact]
    public async Task Platzhalter_StehenInDerGesamtlisteMitAllenSpalten()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SeiteAsync(kontext, vorbelegt: true);

        await RundeWaehlenAsync(seite, ViewModelTestdaten.HALBFINALE);

        seite.WaitForAssertion(() => seite.FindAll(ZEILEN).Should().HaveCount(2), TimeSpan.FromSeconds(10));
        Zellen(seite, "Spiel.Heim").Should().Equal("1. Gruppe A", "1. Gruppe B");
        Zellen(seite, "Spiel.Auswaerts").Should().Equal("2. Gruppe B", "2. Gruppe A");
        Zellen(seite, "Spiel.Ergebnis").Should().AllBe("-:-");
        seite.FindAll(SPIELTAG).Should().BeEmpty("K.-o.-Runden zeigen Paarungen, keine Spieltage");
    }

    [Fact]
    public async Task Gruppenphase_ZeigtDenErstenSpieltagNachGruppenGegliedert()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SeiteAsync(kontext);

        await RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);

        seite.WaitForAssertion(() => seite.FindAll(ZEILEN).Should().HaveCount(4), TimeSpan.FromSeconds(10));
        seite.Find(KOPFZEILE).TextContent.Should().Contain("12 Spiel(e)");
        seite.FindAll(".trennband").Select(b => b.TextContent.Trim()).Should().Equal("Gruppe A", "Gruppe B");
        Zellen(seite, "Spiel.Kennung").Should().AllBe("ST 1");
        Zellen(seite, "Spiel.Status").Should().AllBe("Geplant");
        seite.Find(VORIGER_SPIELTAG).GetAttribute("aria-disabled").Should().Be("true", "vor dem ersten Spieltag ist Schluss");
        seite.Find(NAECHSTER_SPIELTAG).HasAttribute("aria-disabled").Should().BeFalse();
    }

    [Fact]
    public async Task Spieltage_LassenSichBlaetternUndAlleZeigen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SeiteAsync(kontext);
        await RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);

        await seite.AusloesenAsync(NAECHSTER_SPIELTAG, e => e.Click());

        seite.WaitForAssertion(() => Zellen(seite, "Spiel.Kennung").Should().AllBe("ST 2"));
        await seite.AusloesenAsync(SPIELTAG, e => e.Change("0")); // erster Eintrag: „Alle Spieltage“

        seite.WaitForAssertion(() => seite.FindAll(ZEILEN).Should().HaveCount(12), TimeSpan.FromSeconds(10));
        vm.Fokus.GewaehlterSpieltag.Should().BeNull();
    }

    [Fact]
    public async Task Gruppenfilter_ZeigtNurDieGruppe_AufhebenZeigtAlle()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SeiteAsync(kontext);
        await RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);

        await seite.InvokeAsync(() => vm.GruppeZeigenAsync(2));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Spielplan.Gruppe']").TextContent.Should().Be("Gruppe B"));
        seite.FindAll(ZEILEN).Should().HaveCount(2);
        seite.Find("[data-testid='Spielplan.NaechsteGruppe']").GetAttribute("aria-disabled").Should().Be("true");

        await seite.AusloesenAsync("[data-testid='Spielplan.FilterAufheben']", e => e.Click());

        seite.WaitForAssertion(() => seite.FindAll(ZEILEN).Should().HaveCount(4));
    }

    [Fact]
    public async Task Mannschaft_ZeigtAlleSpieleMitRunde_LeerenFuehrtZurueck()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SeiteAsync(kontext);
        await RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);
        const string SUCHE = "[data-testid='Spielplan.Mannschaft']";

        await seite.AusloesenAsync(SUCHE, e => e.Input("Team 1"));
        await seite.AusloesenAsync(SUCHE, e => e.KeyDown(new KeyboardEventArgs { Key = "Enter" }));

        seite.WaitForAssertion(() => seite.FindAll(ZEILEN).Should().HaveCount(3), TimeSpan.FromSeconds(10));
        seite.Find(KOPFZEILE).TextContent.Should().Contain("Team 1").And.Contain("3 Spiel(e)");
        seite.FindAll("[data-testid='Spiel.Runde']").Select(z => z.TextContent.Trim())
            .Should().AllSatisfy(t => t.Should().StartWith(ViewModelTestdaten.GRUPPENPHASE));
        seite.FindAll("[data-testid='Spielplan.Runden'] [aria-selected='true']").Should().BeEmpty();

        await seite.AusloesenAsync(SUCHE, e => e.Input(""));
        await seite.AusloesenAsync(SUCHE, e => e.Blur());

        seite.WaitForAssertion(() => seite.FindAll(ZEILEN).Should().HaveCount(4), TimeSpan.FromSeconds(10));
        vm.AusgewaehlteRunde!.Name.Should().Be(ViewModelTestdaten.GRUPPENPHASE);
    }

    [Fact]
    public async Task Markieren_WaehltDasSpiel_StrgKlickMarkiertWeitere()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SeiteAsync(kontext);
        await RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);
        seite.WaitForAssertion(() => seite.FindAll(ZEILEN).Should().HaveCount(4), TimeSpan.FromSeconds(10));

        await KlickenAsync(seite, 1);

        seite.WaitForAssertion(() => vm.AusgewaehlteSpiel!.Spielnummer.Should().Be(Nummer(seite, 1)));
        await KlickenAsync(seite, 2, strg: true);

        seite.WaitForAssertion(() => vm.MehrfachAusgewaehlteSpiele.Should().HaveCount(2));
        vm.AusgewaehlteSpiel!.Spielnummer.Should().Be(Nummer(seite, 1), "das zuerst gewählte Spiel bleibt im Formular");
        Markiert(seite).Should().HaveCount(2);
    }

    [Fact]
    public async Task Blaettern_HebtDieAuswahlEinesNichtMehrGezeigtenSpielsAuf()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SeiteAsync(kontext);
        await RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);
        await KlickenAsync(seite, 0);
        seite.WaitForAssertion(() => vm.AusgewaehlteSpiel.Should().NotBeNull());

        await seite.AusloesenAsync(NAECHSTER_SPIELTAG, e => e.Click());

        seite.WaitForAssertion(() => vm.AusgewaehlteSpiel.Should().BeNull());
        vm.MehrfachAusgewaehlteSpiele.Should().BeEmpty();
        Markiert(seite).Should().BeEmpty();
    }

    [Fact]
    public async Task Neuladen_BehaeltDieMarkierung()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SeiteAsync(kontext);
        await RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);
        await KlickenAsync(seite, 1);
        seite.WaitForAssertion(() => vm.FormAktiv.Should().BeTrue());
        var spielId = vm.AusgewaehlteSpiel!.Id;

        await seite.InvokeAsync(() => vm.InstanzSetzenAsync(vm.AusgewaehlteInstanz));

        seite.WaitForAssertion(() => Markiert(seite).Should().ContainSingle(), TimeSpan.FromSeconds(10));
        vm.AusgewaehlteSpiel.Id.Should().Be(spielId);
    }

    private static Task KlickenAsync(IRenderedComponent<TurnierdurchfuehrungSeite> seite, int zeile, bool strg = false) =>
        seite.AusloesenAsync(() => seite.FindAll(ZEILEN)[zeile], e => e.Click(new MouseEventArgs { CtrlKey = strg }));

    private static IReadOnlyList<IElement> Markiert(IRenderedComponent<TurnierdurchfuehrungSeite> seite) =>
        seite.FindAll("[data-testid='Spielplan.Spiele'] [role='row'][aria-selected='true']");

    private static List<string> Zellen(IRenderedComponent<TurnierdurchfuehrungSeite> seite, string kennung) =>
        [.. seite.FindAll($"[data-testid='{kennung}']").Select(z => z.TextContent.Trim())];

    private static int Nummer(IRenderedComponent<TurnierdurchfuehrungSeite> seite, int zeile) =>
        int.Parse(Zellen(seite, "Spiel.Nummer")[zeile]);
}
