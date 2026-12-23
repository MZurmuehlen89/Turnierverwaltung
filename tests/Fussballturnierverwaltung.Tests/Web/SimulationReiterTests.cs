using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Formular;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#805 K1, K3: Zustände des Reiters „Simulation“ und der Sprung dorthin aus dem Spielplan, über dem Turnier
/// aus <see cref="SpielplanWebAufbau"/>. Was simuliert und gefragt wird, prüfen die ViewModel-Tests.</summary>
public class SimulationReiterTests
{
    private const string REITER = "[data-testid='Turnierdurchfuehrung.Reiter.Simulation']";
    private const string RUNDE = "[data-testid='Simulation.Runde']";
    private const string SPIEL = "[data-testid='Simulation.Spiel']";
    private const string VORSCHAU = "[data-testid='Simulation.Vorschau']";
    private const string KARTE = "[data-testid='Spielbericht.Spiel']";
    private const string LEERTEXT = ".spielbericht-leer";
    private const string SIMULIEREN = "Befehlsleiste.TurnierspielSimulieren";
    private const string FOKUSSIEREN = "turnierverwaltung.fokussieren";

    private static readonly TimeSpan _warten = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task OhneTurnier_Leertext()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = kontext.Services.GetRequiredService<TurnierdurchfuehrungViewModel>();
        await vm.AktivierenAsync();
        var seite = kontext.Render<TurnierdurchfuehrungSeite>(p => p.Add(s => s.ViewModel, vm));

        await seite.AusloesenAsync(REITER, e => e.Click());

        seite.WaitForAssertion(() => seite.Find(LEERTEXT).TextContent.Should().StartWith("Spiel auswählen"), _warten);
        seite.FindAll($"{RUNDE} option").Should().ContainSingle("nur der leere Eintrag");
        seite.FindAll(SPIEL).Should().BeEmpty();
    }

    [Fact]
    public async Task DritterReiter_OhneRunde_KeinSpielfeld_NichtsZuSimulieren()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await ReiterAsync(kontext);

        seite.FindAll("[role='tab']").Select(t => t.TextContent.Trim()).Should()
            .Equal("Auslosung", "Spielplan", "Simulation", "Statistik");
        seite.Find(REITER).GetAttribute("aria-selected").Should().Be("true");
        seite.FindAll($"{RUNDE} option").Select(o => o.TextContent).Should().Equal("", "Gruppenphase", "Halbfinale");
        seite.FindAll(SPIEL).Should().BeEmpty();
        seite.Find(LEERTEXT).TextContent.Should().StartWith("Spiel auswählen");
        Befehl(vm, SIMULIEREN).CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task OffenesSpiel_Vorschau_SimulierenZeigtDenBericht_LoeschenWiederDieVorschau()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await ReiterAsync(kontext);
        await RundeUndSpielAsync(seite, vm, "0");
        var spiel = vm.SimulationTab.AusgewaehlteSpiel!;

        seite.WaitForAssertion(() => seite.Find(VORSCHAU).TextContent.Should()
            .Contain(spiel.HeimName).And.Contain(spiel.AuswaertsName), _warten);
        seite.FindAll($"{KARTE}, {LEERTEXT}").Should().BeEmpty();

        await seite.InvokeAsync(() => Befehl(vm, SIMULIEREN).Execute(null));

        seite.WaitForAssertion(() => seite.FindAll(KARTE).Should().ContainSingle(), _warten);
        seite.FindAll(VORSCHAU).Should().BeEmpty();
        seite.Find("[role='status']").TextContent.Should().Contain($"{spiel.HeimName} gegen {spiel.AuswaertsName}");
        seite.WaitForAssertion(
            () => seite.Find($"{SPIEL} option[value='0']").TextContent.Should().MatchRegex(@"\d+:\d+"), _warten);

        await seite.InvokeAsync(() => vm.LoeschenBefehl!.Execute(null));

        seite.WaitForAssertion(() => seite.FindAll(VORSCHAU).Should().ContainSingle(), _warten);
        seite.FindAll(KARTE).Should().BeEmpty();
    }

    [Fact]
    public async Task Platzhalterspiel_SimulierenGesperrt_OhneVorschau()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await ReiterAsync(kontext, vorbelegt: true);

        await RundeUndSpielAsync(seite, vm, "1");

        vm.SimulationTab.AusgewaehlteSpiel!.IstPlatzhalterSpiel.Should().BeTrue();
        Befehl(vm, SIMULIEREN).CanExecute(null).Should().BeFalse();
        seite.FindAll(VORSCHAU).Should().BeEmpty();
        seite.FindAll(LEERTEXT).Should().ContainSingle();
    }

    [Fact]
    public async Task RundeOhneSpiele_LeereSpielauswahl()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await ReiterAsync(kontext);

        await seite.AusloesenAsync(RUNDE, e => e.Change("1"));

        seite.WaitForAssertion(() => seite.FindAll($"{SPIEL} option").Should().ContainSingle("nur der leere Eintrag"), _warten);
        seite.FindAll(LEERTEXT).Should().ContainSingle();
        Befehl(vm, SIMULIEREN).CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Fehlermeldung_StehtAlsAlert()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await ReiterAsync(kontext);

        await seite.InvokeAsync(() => vm.SimulationTab.Fehlermeldung = "Kein Entscheidungsverfahren");

        seite.WaitForAssertion(() => seite.Find("[data-testid='Simulation.Fehler'][role='alert']").TextContent
            .Should().Be("Kein Entscheidungsverfahren"), _warten);
    }

    // Die Ansage-Region bleibt stehen, sonst läse der Screenreader das Ergebnis nach dem Sprung nicht vor.
    [Fact]
    public async Task WaehrendDerVorauswahl_LaedtStattInhalt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await ReiterAsync(kontext);
        await RundeUndSpielAsync(seite, vm, "0");

        await seite.InvokeAsync(() => vm.SimulationTab.IstVorauswahlLadend = true);

        seite.WaitForAssertion(() => seite.Find("[data-testid='Simulation.Laedt']").TextContent.Should().Be("Lädt …"), _warten);
        seite.FindAll($"{VORSCHAU}, {KARTE}, {LEERTEXT}").Should().BeEmpty();
        seite.FindAll("[role='status']").Should().ContainSingle();
    }

    [Fact]
    public async Task SprungAusDemSpielplan_ZeigtDasSpiel_FokussiertDenReiter_AnsehenSimuliertNicht()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, spielplan) = await SpielplanWebAufbau.SeiteAsync(kontext);
        var vm = seite.Instance.ViewModel;
        await SpielplanWaehlenAsync(seite);
        vm.RibbonZusatzGruppen.SelectMany(g => g.Aktionen).Select(a => a.AutomationId).Should()
            .Contain("Befehlsleiste.AusfuehrlichSimulieren").And.Contain("Befehlsleiste.SpielverlaufAnsehen");
        var heim = spielplan.AusgewaehlteSpiel!.HeimName;

        await seite.InvokeAsync(() => spielplan.AusfuehrlichSimulierenBefehl.Execute(null));

        seite.WaitForAssertion(() => seite.Find($"{KARTE} [data-testid='SpielKopf.HeimName']").TextContent.Should().Be(heim), _warten);
        seite.Find(REITER).GetAttribute("aria-selected").Should().Be("true");
        var reiterId = Reiter.TabId("Turnierdurchfuehrung.Reiter", 2);
        // Zuvor setzte schon der Wechsel in den Spielplan den Fokus: Es zählt der letzte Aufruf
        await seite.AbwartenAsync(() => kontext.JSInterop.Invocations[FOKUSSIEREN][^1]
            .Arguments.Should().Equal(reiterId));
        var stand = seite.Find($"{KARTE} [data-testid='SpielKopf.Score']").TextContent;

        await seite.AusloesenAsync(SpielplanWebAufbau.REITER, e => e.Click());
        await SpielplanWaehlenAsync(seite);
        await seite.InvokeAsync(() => spielplan.SpielverlaufAnsehenBefehl.Execute(null));

        seite.WaitForAssertion(() => seite.Find($"{KARTE} [data-testid='SpielKopf.Score']").TextContent.Should().Be(stand), _warten);
        seite.Find($"{KARTE} [data-testid='SpielKopf.HeimName']").TextContent.Should().Be(heim);
    }

    // ── Aufbau ────────────────────────────────────────────────────────────

    // Die Seite im Reiter „Simulation“, ohne gewählte Runde.
    private static async Task<(IRenderedComponent<TurnierdurchfuehrungSeite> Seite, TurnierdurchfuehrungViewModel Vm)> ReiterAsync(
        BunitContext kontext, bool vorbelegt = false)
    {
        var (seite, _) = await SpielplanWebAufbau.SeiteAsync(kontext, vorbelegt);
        await seite.AusloesenAsync(REITER, e => e.Click());
        seite.WaitForAssertion(() => seite.FindAll($"{RUNDE} option").Should().HaveCount(3), _warten);
        return (seite, seite.Instance.ViewModel);
    }

    private static async Task RundeUndSpielAsync(
        IRenderedComponent<TurnierdurchfuehrungSeite> seite, TurnierdurchfuehrungViewModel vm, string runde)
    {
        await seite.AusloesenAsync(RUNDE, e => e.Change(runde));
        seite.WaitForAssertion(() => seite.FindAll($"{SPIEL} option").Count.Should().BeGreaterThan(1), _warten);
        await seite.AusloesenAsync(SPIEL, e => e.Change("0"));
        vm.SimulationTab.AusgewaehlteSpiel.Should().NotBeNull();
    }

    private static async Task SpielplanWaehlenAsync(IRenderedComponent<TurnierdurchfuehrungSeite> seite)
    {
        await SpielplanWebAufbau.RundeWaehlenAsync(seite, "Gruppenphase");
        await seite.AusloesenAsync(() => seite.FindAll(SpielplanWebAufbau.ZEILEN)[0], e => e.Click());
    }

    private static System.Windows.Input.ICommand Befehl(TurnierdurchfuehrungViewModel vm, string kennung) =>
        vm.RibbonZusatzGruppen.SelectMany(g => g.Aktionen).Single(a => a.AutomationId == kennung).Befehl!;
}
