using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Wann die Befehlsleiste sofort neu gebaut werden muss (#746): bei anderen Befehlen. Gleiche Befehle dürfen die
/// Knöpfe stehen lassen, bis der verzögerte Neuaufbau (#338) läuft.</summary>
public class GezeigteBefehleTests
{
    [Fact]
    public async Task Rundenwechsel_InDerVorbelegung_HatAndereBefehle()
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        umgebung.Vorbereiten(ctx => ctx.TurnierRunden.Add(new TurnierRunde
        {
            Name = "Finale", Reihenfolge = 3, Rundenart = Rundenart.Finale, PaarungFestVorgegeben = true,
            EingangsMannschaftsanzahl = 2, AusgangsMannschaftsanzahl = 1,
            TurnierInstanz = ctx.TurnierInstanzen.Single(i => i.Name == TURNIERNAME)
        }));
        var vm = umgebung.Erzeugen<VorbelegungViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        vm.AusgewaehlteRunde = vm.Runden[0];
        var gezeigt = Gemerkt(vm);

        vm.AusgewaehlteRunde = vm.Runden[1];

        gezeigt.WeichenAb(((IRibbonAware)vm).NeuUnterpunkte, vm.RibbonZusatzGruppen)
            .Should().BeTrue("„Zurücksetzen“ gehört noch zur vorigen Runde");
    }

    [Fact]
    public async Task Reiterwechsel_HatAndereBefehle()
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        umgebung.Erzeugen<AusgewaehlteTurnierInstanzService>().TurnierInstanzId = instanz.Id;
        var seite = umgebung.Erzeugen<TurnierlisteViewModel>();
        await seite.AktivierenAsync();
        var koordinator = seite.TabKoordinator;
        koordinator.AktiverTabIndex = Array.IndexOf(koordinator.Tabs, seite.VorbelegungVm);
        seite.VorbelegungVm.AusgewaehlteRunde = seite.VorbelegungVm.Runden.Single();
        await koordinator.SequenziellMitDbContextSchutzAsync(() => Task.CompletedTask);
        var gezeigt = Gemerkt(seite);

        koordinator.AktiverTabIndex = 0;

        gezeigt.WeichenAb(seite.NeuUnterpunkte, seite.RibbonZusatzGruppen).Should().BeTrue();
    }

    [Fact]
    public async Task Spielauswahl_ImSpielplan_HatDieselbenBefehle()
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        await VorbelegungAbschliessenAsync(umgebung, instanz);
        var vm = umgebung.Erzeugen<SpielplanViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Name == GRUPPENPHASE);
        vm.AusgewaehlteSpiel = vm.Spiele[0];
        var gezeigt = Gemerkt(vm);

        vm.AusgewaehlteSpiel = vm.Spiele[1];

        gezeigt.WeichenAb(((IRibbonAware)vm).NeuUnterpunkte, vm.RibbonZusatzGruppen)
            .Should().BeFalse("schnelles Durchklicken soll die Leiste nur einmal neu bauen");
    }

    [Fact]
    public void Enthaelt_NurDieBefehleDesGemerktenStands()
    {
        var alt = new RelayCommand(() => { });
        var bleibt = new RelayCommand(() => { });
        var gezeigt = new GezeigteBefehle();

        gezeigt.Merken([], [new RibbonGruppe
        {
            Header = "Gruppe",
            Aktionen = [new RibbonAktion { Header = "Menü", Unteraktionen = [new RibbonUnteraktion("Punkt", bleibt)] }]
        }]);

        gezeigt.Enthaelt(bleibt).Should().BeTrue("auch Menüpunkte zählen");
        gezeigt.Enthaelt(alt).Should().BeFalse();
    }

    private static GezeigteBefehle Gemerkt(IRibbonAware seite)
    {
        var gezeigt = new GezeigteBefehle();
        gezeigt.Merken(seite.NeuUnterpunkte, seite.RibbonZusatzGruppen);
        return gezeigt;
    }
}
