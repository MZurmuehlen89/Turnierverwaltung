using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Anzeige;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#806 K5/K8: der Bereich „Tabellenverlauf“ im Web, über zwei Vierergruppen mit drei Spieltagen.</summary>
public class StatistikTabellenverlaufTests
{
    private const string GRUPPEN = "[data-testid='Tabellenverlauf.Gruppe'] button";
    private const string RUNDE = "[data-testid='Tabellenverlauf.Runde']";
    private const string HERVORHEBEN = "[data-testid='Tabellenverlauf.Hervorheben']";
    private const string LEGENDE = "[data-testid='Tabellenverlauf.Hervorhebung']";
    private const string STAND = "[data-testid='Tabellenverlauf.Stand']";
    private const string HINWEIS = "[data-testid='Tabellenverlauf.Hinweis']";
    private const string DIAGRAMM = "[data-testid='Tabellenverlauf.Diagramm']";
    private const string SPALTE = "rect.verlauf-spalte";
    private static readonly TimeSpan WARTEN = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Bereich_ZeigtGruppenLegendeDiagrammUndTabellen()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await OeffnenAsync(kontext);
        var verlauf = vm.TabellenVerlauf.Verlauf!;

        reiter.FindAll(RUNDE).Should().BeEmpty("nur die Gruppenphase hat eine Tabelle");
        reiter.FindAll(GRUPPEN).Select(k => k.TextContent.Trim()).Should().Equal(vm.TabellenVerlauf.Gruppen.Select(g => g.Name));
        reiter.FindAll(LEGENDE).Should().ContainSingle()
            .Which.TextContent.Should().Contain(verlauf.Mannschaften[0].Mannschaft.Name);
        reiter.FindAll("polyline.verlauf-grau").Should().HaveCount(3);
        reiter.FindAll("polyline.verlauf-hervor").Should().ContainSingle();
        reiter.WaitForAssertion(() => reiter.FindAll("[data-testid='Tabelle.Gruppe']").Should().NotBeEmpty(), WARTEN);
    }

    [Fact]
    public async Task Rundenwahl_ErscheintErstMitZweiTabellenrunden_UndWechseltDenVerlauf()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext, anpassen: daten => daten.TurnierRunden.Add(new TurnierRunde
        {
            TurnierInstanzId = daten.TurnierInstanzen.Single().Id, Name = "Abschlussliga", Reihenfolge = 3,
            Rundenart = Rundenart.Liga, EingangsMannschaftsanzahl = 4, AusgangsMannschaftsanzahl = 1
        }));
        await WaehlenAsync(reiter, vm);
        reiter.WaitForAssertion(() => reiter.FindAll($"{RUNDE} option").Select(o => o.TextContent)
            .Should().Equal(ViewModelTestdaten.GRUPPENPHASE, "Abschlussliga"), WARTEN);

        await reiter.AusloesenAsync(RUNDE, e => e.Change("1"));

        reiter.WaitForAssertion(() =>
        {
            vm.TabellenVerlauf.AusgewaehlteRunde!.Name.Should().Be("Abschlussliga");
            reiter.Find(HINWEIS).TextContent.Should().Be(vm.TabellenVerlauf.Hinweis);
            reiter.FindAll(DIAGRAMM).Should().BeEmpty("die Liga hat noch keine Spiele");
        }, WARTEN);
    }

    [Fact]
    public async Task Hervorheben_UeberDasAuswahlfeld_BietetDieGewaehlteNichtMehrAn()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await OeffnenAsync(kontext);
        var namen = vm.TabellenVerlauf.Verlauf!.Mannschaften.Select(m => m.Mannschaft.Name).ToList();
        reiter.FindAll($"{HERVORHEBEN} option").Select(o => o.TextContent).Should().Equal(namen.Skip(1).Prepend("auswählen …"));

        await reiter.AusloesenAsync(HERVORHEBEN, e => e.Change("1"));

        reiter.WaitForAssertion(() =>
        {
            vm.TabellenVerlauf.Hervorhebungen.Select(h => h.Name).Should().Equal(namen[0], namen[2]);
            reiter.FindAll(LEGENDE).Should().HaveCount(2);
            reiter.FindAll($"{HERVORHEBEN} option").Select(o => o.TextContent).Should().Equal("auswählen …", namen[1], namen[3]);
        });
    }

    [Fact]
    public async Task Legende_HebtAufUndSetztDenFokusAufDasAuswahlfeld()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await OeffnenAsync(kontext);

        await reiter.AusloesenAsync(LEGENDE, e => e.Click());

        reiter.WaitForAssertion(() => reiter.FindAll(LEGENDE).Should().BeEmpty());
        vm.TabellenVerlauf.Hervorhebungen.Should().BeEmpty();
        await reiter.AbwartenAsync(() => kontext.JSInterop.Invocations
            .Last(i => i.Identifier == "turnierverwaltung.fokussieren").Arguments[0].Should().Be("Tabellenverlauf-Hervorheben"));
    }

    [Fact]
    public async Task Stand_UeberDasFeld_HinterlegtDenSpieltagImDiagramm()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await OeffnenAsync(kontext);

        await reiter.AusloesenAsync(STAND, e => e.Change("2"));

        reiter.WaitForAssertion(() =>
        {
            vm.TabellenVerlauf.Tabellen.BisSpieltag.Should().Be(2);
            reiter.FindAll(SPALTE).Select(s => s.GetAttribute("data-status")).Should().Equal(null, "gewaehlt", null);
        }, WARTEN);
    }

    [Fact]
    public async Task Diagramm_KlickAufSpieltag_SchaltetDenStandUmUndWiederZurueck()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await OeffnenAsync(kontext);

        await reiter.AusloesenAsync($"{SPALTE}[data-spieltag='1']", e => e.Click());

        reiter.WaitForAssertion(() =>
        {
            vm.TabellenVerlauf.Tabellen.BisSpieltag.Should().Be(1);
            reiter.Find($"{STAND} option[value='1']").TextContent.Should().Be("nach dem 1. Spieltag");
            reiter.Find(STAND).GetAttribute("value").Should().Be("1");
        }, WARTEN);

        await reiter.AusloesenAsync($"{SPALTE}[data-spieltag='1']", e => e.Click());

        reiter.WaitForAssertion(() => vm.TabellenVerlauf.Tabellen.BisSpieltag.Should().BeNull(), WARTEN);
    }

    [Fact]
    public async Task Diagramm_KlickAufLinie_HebtHervor()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await OeffnenAsync(kontext);
        var zweite = vm.TabellenVerlauf.Verlauf!.Mannschaften[1].Mannschaft;

        await reiter.AusloesenAsync($"polyline.verlauf-treffer[data-mannschaft='{zweite.Id}']", e => e.Click());

        reiter.WaitForAssertion(() => vm.TabellenVerlauf.Hervorhebungen.Should().Contain(h => h.MannschaftId == zweite.Id));
        reiter.WaitForAssertion(() => reiter.FindAll("polyline.verlauf-hervor").Should().HaveCount(2));
    }

    [Fact]
    public async Task Gruppenwechsel_ZeigtDenVerlaufDerGruppe()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await OeffnenAsync(kontext);

        await reiter.AusloesenAsync(() => reiter.FindAll(GRUPPEN)[1], e => e.Click());

        reiter.WaitForAssertion(() =>
        {
            vm.TabellenVerlauf.Verlauf!.GruppenNummer.Should().Be(vm.TabellenVerlauf.Gruppen[1].Nummer);
            reiter.FindAll(LEGENDE).Should().ContainSingle().Which.TextContent
                .Should().Contain(vm.TabellenVerlauf.Verlauf.Mannschaften[0].Mannschaft.Name);
        }, WARTEN);
    }

    [Fact]
    public async Task OhneErgebnisse_SagtWannDerVerlaufErscheint()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext, mitErgebnissen: false);

        await WaehlenAsync(reiter, vm);

        reiter.WaitForAssertion(() => reiter.Find(HINWEIS).TextContent.Should().Be(vm.TabellenVerlauf.Hinweis), WARTEN);
        reiter.FindAll(DIAGRAMM).Should().BeEmpty();
        reiter.FindAll(HERVORHEBEN).Should().BeEmpty();
    }

    private static Task WaehlenAsync(IRenderedComponent<StatistikReiter> reiter, StatistikViewModel vm) =>
        reiter.InvokeAsync(() => vm.AusgewaehlteAuswertung =
            vm.Auswertungen.Single(a => a.Art == StatistikAuswertungsart.Tabellenverlauf));

    private static async Task<(IRenderedComponent<StatistikReiter> Reiter, StatistikViewModel Vm)> OeffnenAsync(BunitContext kontext)
    {
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);
        await WaehlenAsync(reiter, vm);
        reiter.WaitForAssertion(() => reiter.FindAll(DIAGRAMM).Should().ContainSingle(), WARTEN);
        await reiter.InvokeAsync(() => reiter.FindComponent<VerlaufDiagramm>().Instance.BreiteGemessen(800));
        return (reiter, vm);
    }
}
