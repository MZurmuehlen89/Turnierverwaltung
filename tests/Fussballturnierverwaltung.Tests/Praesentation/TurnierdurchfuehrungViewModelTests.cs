using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Turnierdurchführung ohne Oberfläche (#803): Ein nicht gespeichertes Ergebnis geht beim Reiter-, Turnier-,
/// Runden- und Seitenwechsel nicht still verloren.</summary>
public class TurnierdurchfuehrungViewModelTests
{
    private const int AUSLOSUNG = 0;
    private const int SPIELPLAN = 1;

    [Fact]
    public async Task Reiterwechsel_MitUngespeichertemErgebnis_Abbrechen_BleibtBeimSpielplan()
    {
        using var umgebung = new ViewModelUmgebung();
        var (vm, spielplan) = await MitEingabeAsync(umgebung);

        await ReiterWechselnAsync(vm, AUSLOSUNG);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        vm.TabKoordinator.AktiverTabIndex.Should().Be(SPIELPLAN);
        spielplan.Formular.HeimToreRegulaer.Should().Be("2");
        spielplan.HatUngespeicherteAenderungen.Should().BeTrue();
    }

    [Fact]
    public async Task Rundenwechsel_MitUngespeichertemErgebnis_Abbrechen_BleibtBeiDerRunde()
    {
        using var umgebung = new ViewModelUmgebung();
        var (vm, spielplan) = await MitEingabeAsync(umgebung);
        var runde = spielplan.AusgewaehlteRunde!;

        spielplan.RundenlistenAuswahl = spielplan.Runden.First(r => r.Id != runde.Id);
        await AbwartenAsync(vm);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        spielplan.AusgewaehlteRunde!.Id.Should().Be(runde.Id);
        spielplan.Formular.HeimToreRegulaer.Should().Be("2");
        vm.HatUngespeicherteAenderungen.Should().BeTrue("daran hängt die Rückfrage beim Seitenwechsel");
    }

    [Theory]
    [InlineData(UngespeichertAntwort.Speichern, 1)]
    [InlineData(UngespeichertAntwort.Verwerfen, 0)]
    public async Task Reiterwechsel_MitUngespeichertemErgebnis_SpeichertNurAufWunsch(UngespeichertAntwort antwort, int ergebnisse)
    {
        using var umgebung = new ViewModelUmgebung();
        var (vm, spielplan) = await MitEingabeAsync(umgebung);
        umgebung.Dialog.UngespeichertAntwort = antwort;

        await ReiterWechselnAsync(vm, AUSLOSUNG);

        vm.TabKoordinator.AktiverTabIndex.Should().Be(AUSLOSUNG);
        spielplan.HatUngespeicherteAenderungen.Should().BeFalse();
        umgebung.Kontext.SpielErgebnisse.Count().Should().Be(ergebnisse);
    }

    [Fact]
    public async Task Turnierwahl_MitUngespeichertemErgebnis_Abbrechen_OeffnetDieAuswahlNicht()
    {
        using var umgebung = new ViewModelUmgebung();
        var (vm, spielplan) = await MitEingabeAsync(umgebung);

        await vm.TurnierWaehlenCommand.ExecuteAsync(null);

        umgebung.Dialog.TurnierAuswahlen.Should().Be(0);
        spielplan.Formular.HeimToreRegulaer.Should().Be("2");
    }

    [Theory]
    [InlineData(UngespeichertAntwort.Speichern, "2")]
    [InlineData(UngespeichertAntwort.Verwerfen, "")]
    public async Task Turnierwahl_MitUngespeichertemErgebnis_ZeigtDanachDenGespeichertenStand(
        UngespeichertAntwort antwort, string heimtore)
    {
        using var umgebung = new ViewModelUmgebung();
        var (vm, spielplan) = await MitEingabeAsync(umgebung);
        var spielId = spielplan.AusgewaehlteSpiel!.Id;
        umgebung.Dialog.UngespeichertAntwort = antwort;

        await vm.TurnierWaehlenCommand.ExecuteAsync(null);

        umgebung.Dialog.TurnierAuswahlen.Should().Be(1);
        spielplan.AusgewaehlteSpiel.Id.Should().Be(spielId, "die Auswahl kann noch abgebrochen werden");
        spielplan.Formular.HeimToreRegulaer.Should().Be(heimtore);
        spielplan.HatUngespeicherteAenderungen.Should().BeFalse();
        spielplan.AusgewaehlteSpiel.HatErgebnis.Should().Be(antwort == UngespeichertAntwort.Speichern);
    }

    [Fact]
    public async Task SprungZurSimulation_Abgebrochen_SimuliertAuchSpaeterNicht()
    {
        using var umgebung = new ViewModelUmgebung();
        var (vm, spielplan) = await MitEingabeAsync(umgebung);

        spielplan.AusfuehrlichSimulierenBefehl.Execute(null);
        await AbwartenAsync(vm);

        vm.TabKoordinator.AktiverTabIndex.Should().Be(SPIELPLAN);
        vm.SimulationTab.Vorauswahl.Should().BeNull();
    }

    [Fact]
    public async Task OhneSimulationsReiter_WirdErWederGeladenNochAngeboten()
    {
        using var umgebung = new ViewModelUmgebung(dienste =>
            dienste.AddSingleton(new TurnierReiterAngebot(Simulation: false, Statistik: false)));
        var (vm, spielplan) = await MitEingabeAsync(umgebung);

        vm.SimulationTab.Runden.Should().BeEmpty();
        spielplan.RibbonZusatzGruppen.SelectMany(g => g.Aktionen).Select(a => a.AutomationId).Should()
            .Contain("Befehlsleiste.Simulieren")
            .And.NotContain(["Befehlsleiste.AusfuehrlichSimulieren", "Befehlsleiste.SpielverlaufAnsehen"]);
    }

    /// <summary>Gruppenphase mit offenem Spiel, im Spielplan gewählt, 2:0 eingetippt und nicht gespeichert.</summary>
    private static async Task<(TurnierdurchfuehrungViewModel, SpielplanViewModel)> MitEingabeAsync(ViewModelUmgebung umgebung)
    {
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        umgebung.Erzeugen<AusgewaehlteTurnierInstanzService>().TurnierInstanzId = instanz.Id;
        var vm = umgebung.Erzeugen<TurnierdurchfuehrungViewModel>();
        await vm.AktivierenAsync();
        await ReiterWechselnAsync(vm, SPIELPLAN);

        var spielplan = vm.SpielplanUndBaumTab.SpielplanVm;
        spielplan.AusgewaehlteRunde = spielplan.Runden.Single(r => r.Name == GRUPPENPHASE);
        await AbwartenAsync(vm);
        spielplan.AusgewaehlteSpiel = spielplan.Spiele[0];
        await AbwartenAsync(vm);
        spielplan.Formular.HeimToreRegulaer = "2";
        spielplan.Formular.AuswaertsToreRegulaer = "0";
        spielplan.HatUngespeicherteAenderungen.Should().BeTrue();
        return (vm, spielplan);
    }

    private static Task ReiterWechselnAsync(TurnierdurchfuehrungViewModel vm, int reiter)
    {
        vm.TabKoordinator.AktiverTabIndex = reiter;
        return AbwartenAsync(vm);
    }

    /// <summary>Wartet, bis die angestoßenen Ladevorgänge den gemeinsamen DbContext-Schutz wieder freigegeben haben.</summary>
    private static Task AbwartenAsync(TurnierdurchfuehrungViewModel vm) =>
        vm.TabKoordinator.SequenziellMitDbContextSchutzAsync(() => Task.CompletedTask);
}
