using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Spielplan ohne Oberfläche (#785): Platzhalter-Vorschau und Blättern zwischen den Gruppen, die
/// <c>PlatzhalterVorschauTests</c> und <c>GruppenBlaetternTests</c> bisher mit App und Klicks geprüft haben. Die
/// Szenarien behalten Ribbon, Gruppenkopf und die Bindung der Blätterknöpfe. Das Kontextmenü entsteht im Code-Behind und
/// bleibt im GUI-Test.</summary>
public class SpielplanViewModelTests
{
    [Fact]
    public async Task PlatzhalterVorschau_ZeigtDieGruppenersteUndZweiteUeberKreuz_AusgeschaltetStehenDiePlatzhalterDa()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = await SpielplanOeffnenAsync(umgebung, mitSpieltagEins: true);
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Name == HALBFINALE);
        Paarungen(vm).Should().Equal(KreuzPaarungen, "davor stehen die Platzhalter da");

        Vorschau(vm).Befehl!.Execute(null);

        var erwartet = Paarungen(vm);
        erwartet.Should().OnlyContain(name => name.StartsWith('(') && name.EndsWith(')'),
            "die Vorschau zeigt die voraussichtlichen Mannschaften in Klammern");
        erwartet.Should().OnlyHaveUniqueItems();

        Vorschau(vm).Befehl!.Execute(null);

        Paarungen(vm).Should().Equal(KreuzPaarungen, "ausgeschaltet stehen wieder die Platzhalter da");
    }

    [Fact]
    public async Task Blaettern_IstAnDenEndenGesperrt()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = await SpielplanOeffnenAsync(umgebung);
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Name == GRUPPENPHASE);

        await vm.GruppeZeigenAsync(1);

        vm.VorigeGruppeBefehl.CanExecute(null).Should().BeFalse("vor der ersten Gruppe hört das Blättern auf");
        vm.NaechsteGruppeBefehl.CanExecute(null).Should().BeTrue();

        vm.NaechsteGruppeBefehl.Execute(null);

        vm.AusgewaehlteGruppe!.GruppenNummer.Should().Be(2);
        vm.NaechsteGruppeBefehl.CanExecute(null).Should().BeFalse("hinter der letzten Gruppe hört das Blättern auf");
        vm.VorigeGruppeBefehl.CanExecute(null).Should().BeTrue();

        vm.VorigeGruppeBefehl.Execute(null);

        vm.AusgewaehlteGruppe.GruppenNummer.Should().Be(1);
    }

    private static async Task<SpielplanViewModel> SpielplanOeffnenAsync(ViewModelUmgebung umgebung, bool mitSpieltagEins = false)
    {
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        await VorbelegungAbschliessenAsync(umgebung, instanz);
        if (mitSpieltagEins) SpieltagEinsSpielen(umgebung);
        var vm = umgebung.Erzeugen<SpielplanViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        return vm;
    }

    private static void SpieltagEinsSpielen(ViewModelUmgebung umgebung) =>
        umgebung.Vorbereiten(ctx =>
        {
            var offene = ctx.Spiele.Where(s => s.Spieltag == 1 && s.HeimMannschaftId != null).ToList();
            foreach (var spiel in offene)
            {
                spiel.Status = SpielStatus.Abgeschlossen;
                ctx.SpielErgebnisse.Add(new SpielErgebnis
                {
                    SpielId = spiel.Id, HeimToreRegulaer = 2, AuswaertsToreRegulaer = 0,
                    EntscheidungArt = EntscheidungArt.RegulaereSpielzeit, SiegerMannschaftId = spiel.HeimMannschaftId
                });
            }
        });

    private static List<string> Paarungen(SpielplanViewModel vm) =>
        [.. vm.Spiele.SelectMany(s => new[] { s.HeimName, s.AuswaertsName })];

    private static Fussballturnierverwaltung.Praesentation.Ribbon.RibbonAktion Vorschau(SpielplanViewModel vm) =>
        vm.RibbonZusatzGruppen.SelectMany(g => g.Aktionen)
            .Single(a => a.AutomationId == "Befehlsleiste.PlatzhalterVorschau");
}
