using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Anzeige;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#806 K4: der Bereich „Mannschaft“ im Web samt Kurve je Tabellenrunde (K5).</summary>
public class StatistikMannschaftTests
{
    private const string SUCHE = "[data-testid='Statistik.Mannschaftswahl']";
    private const string HINWEIS = "[data-testid='Statistik.Mannschaftshinweis']";
    private const string KOPF = "[data-testid='Statistik.Kopf']";
    private const string BLOCK = "[data-testid='Statistik.Block']";
    private const string SPIEL = "[data-testid='Statistik.Spiel']";
    private const string VERLAUF = "[data-testid='Statistik.Verlauf']";
    private const string OEFFNEN = "[data-testid='Statistik.VerlaufOeffnen']";

    [Fact]
    public async Task OhneWahl_ZeigtSuchfeldUndSagtWieManWaehlt()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);

        await reiter.InvokeAsync(() => vm.AusgewaehlteAuswertung =
            vm.Auswertungen.Single(a => a.Art == StatistikAuswertungsart.Mannschaft));

        reiter.WaitForAssertion(() => reiter.FindAll(SUCHE).Should().ContainSingle());
        reiter.Find(HINWEIS).TextContent.Should().Be(vm.Mannschaft.Hinweis);
        reiter.FindAll(KOPF).Should().BeEmpty();
    }

    [Fact]
    public async Task Suchfeld_ZeigtDieGesuchteMannschaft()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);
        await reiter.InvokeAsync(() => vm.AusgewaehlteAuswertung =
            vm.Auswertungen.Single(a => a.Art == StatistikAuswertungsart.Mannschaft));

        reiter.WaitForAssertion(() => reiter.FindAll(SUCHE).Should().ContainSingle());

        await reiter.AusloesenAsync(SUCHE, e => e.Input("Team 3"));
        await reiter.AusloesenAsync(SUCHE, e => e.KeyDown("Enter"));

        reiter.WaitForAssertion(() => reiter.Find($"{KOPF} h3").TextContent.Should().Be("Team 3"));
        reiter.FindAll(HINWEIS).Should().BeEmpty();
    }

    [Fact]
    public async Task Seite_ZeigtKopfBilanzKennzahlenUndSpiele()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);

        await ZeigenAsync(reiter, vm);

        var seite = vm.Mannschaft.Seite!;
        reiter.Find($"{KOPF} h3").TextContent.Should().Be(seite.Mannschaft.Name);
        reiter.Find($"{KOPF} .nebentext").TextContent.Should().Be(seite.Untertitel);
        reiter.FindAll($"{KOPF} .formkaestchen").Select(k => k.TextContent.Trim())
            .Should().Equal(seite.Form.Select(f => f.Buchstabe));
        reiter.FindAll("[data-testid='Statistik.Bilanz'] [data-testid='Statistik.Zeile']")
            .Select(z => z.QuerySelector("[data-testid='Statistik.Mannschaft']")!.TextContent.Trim())
            .Should().Equal(seite.Bilanz.Zeilen.Select(z => z.Name));

        var titel = seite.Bloecke.Select(b => b.Titel).Append("Tore nach Spielabschnitt");
        reiter.FindAll($"{BLOCK} h3").Select(h => h.TextContent).Should().Equal(titel);
        reiter.FindAll($"{BLOCK} tbody tr").Select(z => z.QuerySelector("th")!.TextContent)
            .Should().Equal(seite.Bloecke.SelectMany(b => b.Kennzahlen).Select(k => k.Bezeichnung)
                .Concat(seite.Torabschnitte.Select(a => a.Bezeichnung)));

        reiter.FindAll(SPIEL).Select(z => string.Join('|',
                z.QuerySelectorAll("[data-feld]").Select(c => c.TextContent.Trim())))
            .Should().Equal(seite.Spiele.Select(s => $"{s.Ausgang.Buchstabe}|{s.Runde}|{s.Ort}|{s.Gegner.Name}|{s.Ergebnis}|{s.Detail}"));
    }

    [Fact]
    public async Task AlleSpieleImSpielplan_FordertDenWechselAn()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);
        await ZeigenAsync(reiter, vm);
        int? angefordert = null;
        vm.MannschaftsSpieleAngefordert += (_, id) => angefordert = id;

        await reiter.AusloesenAsync("[data-testid='Statistik.AlleSpiele']", e => e.Click());

        angefordert.Should().Be(vm.Mannschaft.Seite!.Mannschaft.Id);
    }

    [Fact]
    public async Task ImTabellenverlaufOeffnen_WechseltMitDerMannschaftHervorgehoben()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);
        await ZeigenAsync(reiter, vm);
        var mannschaft = vm.Mannschaft.Seite!.Mannschaft;
        reiter.WaitForAssertion(() => reiter.Find($"{VERLAUF} h3").TextContent
            .Should().Be($"Tabellenplatz · {vm.MannschaftsVerlauf.Bloecke.Single().Titel}"), TimeSpan.FromSeconds(10));
        var rundeId = vm.MannschaftsVerlauf.Bloecke.Single().RundeId;

        await reiter.AusloesenAsync(OEFFNEN, e => e.Click());

        vm.IstTabellenverlaufsbereich.Should().BeTrue();
        reiter.WaitForAssertion(() =>
        {
            vm.TabellenVerlauf.AusgewaehlteRunde!.Id.Should().Be(rundeId);
            vm.TabellenVerlauf.Hervorhebungen.Select(h => h.MannschaftId).Should().Equal(mannschaft.Id);
        }, TimeSpan.FromSeconds(10));
        reiter.WaitForAssertion(() => kontext.JSInterop.Invocations
            .Last(i => i.Identifier == "turnierverwaltung.fokussieren").Arguments[0].Should().Be("Statistik.Titel"));
    }

    [Fact]
    public async Task TabellenplatzKarte_ZeigtDieKurveMitDerMannschaftHervorgehoben()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);

        await KurveZeigenAsync(reiter, vm);

        var mannschaft = vm.Mannschaft.Seite!.Mannschaft;
        reiter.Find($"{VERLAUF} polyline.verlauf-hervor").GetAttribute("data-mannschaft").Should().Be($"{mannschaft.Id}");
        reiter.FindAll($"{VERLAUF} polyline.verlauf-grau").Should().HaveCount(3);
    }

    [Fact]
    public async Task Kurve_KlickAufEinenSpieltag_OeffnetDenVerlaufZuDiesemStand()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);
        await KurveZeigenAsync(reiter, vm);
        var mannschaft = vm.Mannschaft.Seite!.Mannschaft;

        await reiter.AusloesenAsync($"{VERLAUF} rect.verlauf-spalte[data-spieltag='2']", e => e.Click());

        vm.IstTabellenverlaufsbereich.Should().BeTrue();
        reiter.WaitForAssertion(() =>
        {
            vm.TabellenVerlauf.Tabellen.BisSpieltag.Should().Be(2);
            vm.TabellenVerlauf.Hervorhebungen.Select(h => h.MannschaftId).Should().Equal(mannschaft.Id);
        }, TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Kurve_KlickAufEineAndereLinie_OeffnetDenVerlaufMitBeiden()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);
        await KurveZeigenAsync(reiter, vm);
        var mannschaft = vm.Mannschaft.Seite!.Mannschaft;
        var andere = vm.MannschaftsVerlauf.Bloecke.Single().Verlauf.Mannschaften.First(m => m.Mannschaft.Id != mannschaft.Id).Mannschaft;

        await reiter.AusloesenAsync($"{VERLAUF} polyline.verlauf-treffer[data-mannschaft='{andere.Id}']", e => e.Click());

        reiter.WaitForAssertion(() => vm.TabellenVerlauf.Hervorhebungen.Select(h => h.MannschaftId)
            .Should().Equal(mannschaft.Id, andere.Id), TimeSpan.FromSeconds(10));
    }

    private static async Task KurveZeigenAsync(IRenderedComponent<StatistikReiter> reiter, StatistikViewModel vm)
    {
        await ZeigenAsync(reiter, vm);
        reiter.WaitForAssertion(() => reiter.FindAll(VERLAUF).Should().ContainSingle(), TimeSpan.FromSeconds(10));
        await reiter.InvokeAsync(() => reiter.FindComponent<VerlaufDiagramm>().Instance.BreiteGemessen(800));
    }

    private static async Task ZeigenAsync(IRenderedComponent<StatistikReiter> reiter, StatistikViewModel vm)
    {
        await reiter.InvokeAsync(() => vm.MannschaftsStatistikAnzeigen(vm.Tabelle!.Zeilen[0].Mannschaft!.Id));
        reiter.WaitForAssertion(() => reiter.FindAll(KOPF).Should().ContainSingle());
    }
}
