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
    private static readonly string[] _vorschau = ["(Team 1)", "(Team 7)", "(Team 5)", "(Team 3)"];

    [Fact]
    public async Task PlatzhalterVorschau_ZeigtDieGruppenersteUndZweiteUeberKreuz_AusgeschaltetStehenDiePlatzhalterDa()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = await SpielplanOeffnenAsync(umgebung, mitSpieltagEins: true);
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Name == HALBFINALE);
        Paarungen(vm).Should().Equal(KreuzPaarungen, "davor stehen die Platzhalter da");

        Vorschau(vm).Befehl!.Execute(null);

        // Spieltag 1 endet je 2:0 für das Heimteam: 1–4, 3–2, 5–8, 7–6. Die Ergebnisse trägt ein anderer Scope ein
        // (#803: bis dahin zählte die Tabelle sie wegen des veralteten Status nicht).
        Paarungen(vm).Should().Equal(_vorschau, "die Vorschau zeigt die Gruppenersten und -zweiten über Kreuz");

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

    /// <summary>#513 K5: ein Reiterwechsel setzt dasselbe Turnier erneut.</summary>
    [Fact]
    public async Task Neuladen_BehaeltRundeUndSpielauswahl()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = await SpielplanOeffnenAsync(umgebung);
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Name == GRUPPENPHASE);
        vm.AusgewaehlteSpiel = vm.Spiele[1];
        var (rundeId, spielId) = (vm.AusgewaehlteRunde.Id, vm.AusgewaehlteSpiel.Id);

        await vm.InstanzSetzenAsync(vm.AusgewaehlteInstanz);

        vm.AusgewaehlteRunde.Id.Should().Be(rundeId);
        vm.AusgewaehlteSpiel.Id.Should().Be(spielId);
        vm.Spiele.Should().Contain(vm.AusgewaehlteSpiel);
    }

    [Fact]
    public async Task Mannschaftsansicht_BleibtBeimNeuladen_UndEndetBeimTurnierwechsel()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = await SpielplanOeffnenAsync(umgebung);
        umgebung.Vorbereiten(ctx => Turnier(ctx, name: "Anderes Turnier"));
        var anderes = umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == "Anderes Turnier");
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Name == GRUPPENPHASE);
        var rundeId = vm.AusgewaehlteRunde.Id;
        await vm.MannschaftsSpieleZeigenAsync(umgebung.Kontext.Mannschaften.OrderBy(m => m.Id).First().Id);
        var spiele = vm.Spiele.Select(s => s.Id).ToList();

        await vm.InstanzSetzenAsync(vm.AusgewaehlteInstanz);

        vm.IstMannschaftsansicht.Should().BeTrue("derselbe Stand, nur neu geladen");
        vm.Spiele.Select(s => s.Id).Should().Equal(spiele);
        await vm.Mannschaftsfilter.BestaetigenAsync(MannschaftsOption.Alle);
        vm.AusgewaehlteRunde.Id.Should().Be(rundeId, "„Alle Mannschaften“ führt in die Runde von vorher zurück");

        await vm.MannschaftsSpieleZeigenAsync(umgebung.Kontext.Mannschaften.OrderBy(m => m.Id).First().Id);
        await vm.InstanzSetzenAsync(anderes);

        vm.IstMannschaftsansicht.Should().BeFalse("ein anderes Turnier beendet den Filter");
        vm.AusgewaehlteRunde.Should().BeNull();
        vm.Spiele.Should().BeEmpty();
    }

    /// <summary>#660: unter dem Ergebnis steht, wer es eingetragen hat; ein offenes Spiel zeigt nichts.</summary>
    [Fact]
    public async Task Spielauswahl_ZeigtWerDasErgebnisEingetragenHat()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = await SpielplanOeffnenAsync(umgebung, mitSpieltagEins: true);
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Name == GRUPPENPHASE);
        var gespielt = umgebung.Kontext.SpielErgebnisse.Select(e => e.SpielId).ToHashSet();

        vm.AusgewaehlteSpiel = vm.Spiele.First(s => gespielt.Contains(s.Id));
        vm.Protokoll.Angelegt.Should().StartWith("Eingetragen von Administrator am ");

        vm.AusgewaehlteSpiel = vm.Spiele.First(s => !gespielt.Contains(s.Id));
        vm.Protokoll.HatAngaben.Should().BeFalse();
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
