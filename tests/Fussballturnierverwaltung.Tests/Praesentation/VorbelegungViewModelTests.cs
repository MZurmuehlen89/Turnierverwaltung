using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Vorbelegung ohne Oberfläche (#785): Platzieren, Entfernen und die Verfügbar-Liste, die
/// <c>VorbelegungVonHandTests</c> bisher mit App und Klicks geprüft hat. Das Szenario bleibt ungekürzt:
/// Platzieren per Doppelklick und Entfernen per Rechtsklick-Menü hängen nur im Code-Behind.</summary>
public class VorbelegungViewModelTests
{
    [Fact]
    public async Task PlatzierenUndEntfernen_HaeltVerfuegbareTeilnehmerUndPlaetzeAufStand()
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        var vm = umgebung.Erzeugen<VorbelegungViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        vm.AusgewaehlteRunde = vm.Runden.Single();
        var workspace = vm.Workspace!;
        var belegung = workspace.Belegung;
        Plaetze(belegung).Should().OnlyContain(name => name == null);
        Verfuegbar(belegung).Should().BeEquivalentTo(KreuzPaarungen);

        foreach (var platzhalter in KreuzPaarungen)
            belegung.Platzieren(belegung.VerfuegbarerTeilnehmer(platzhalter)!, belegung.NaechsterFreierPlatz()!);

        Plaetze(belegung).Should().Equal(KreuzPaarungen);
        Verfuegbar(belegung).Should().BeEmpty();
        workspace.AbschliessenCommand.CanExecute(null).Should().BeTrue("alle Plätze sind besetzt");

        belegung.Entfernen(belegung.KoPaarungen[0].AuswaertsSlot);

        Plaetze(belegung).Should().Equal(KreuzPaarungen[0], null, KreuzPaarungen[2], KreuzPaarungen[3]);
        Verfuegbar(belegung).Should().Equal(KreuzPaarungen[1]);
        workspace.AbschliessenCommand.CanExecute(null).Should().BeFalse("ein Platz ist wieder frei");
    }

    [Fact]
    public async Task Abschliessen_ZeigtDieRundeAlsAbgeschlossen_ZuruecksetzenGibtAllePlaetzeFrei()
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        var vm = umgebung.Erzeugen<VorbelegungViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        vm.AusgewaehlteRunde = vm.Runden.Single();
        var workspace = vm.Workspace!;
        var belegung = workspace.Belegung;
        workspace.ZuruecksetzenCommand.CanExecute(null).Should().BeFalse("noch nicht abgeschlossen");
        foreach (var platzhalter in KreuzPaarungen)
            belegung.Platzieren(belegung.VerfuegbarerTeilnehmer(platzhalter)!, belegung.NaechsterFreierPlatz()!);

        await workspace.AbschliessenCommand.ExecuteAsync(null);

        workspace.Fehlermeldung.Should().BeNull();
        workspace.IstAbgeschlossen.Should().BeTrue();
        vm.AusgewaehlteRunde.StatusText.Should().Be("Abgeschlossen");
        Plaetze(belegung).Should().Equal(KreuzPaarungen);
        Verfuegbar(belegung).Should().BeEmpty();
        workspace.ZuruecksetzenCommand.CanExecute(null).Should().BeTrue();

        await workspace.ZuruecksetzenCommand.ExecuteAsync(null);

        workspace.IstAbgeschlossen.Should().BeFalse();
        Plaetze(belegung).Should().OnlyContain(name => name == null);
        Verfuegbar(belegung).Should().BeEquivalentTo(KreuzPaarungen);
    }

    private static List<string?> Plaetze(Platzbelegung belegung) =>
        [.. belegung.KoPaarungen.SelectMany(p => new[] { p.HeimSlot.Team?.Name, p.AuswaertsSlot.Team?.Name })];

    private static List<string> Verfuegbar(Platzbelegung belegung) =>
        [.. belegung.VerfuegbareTeilnehmerGefiltert.Select(t => t.Name)];
}
