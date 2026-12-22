using FluentAssertions;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.EntityFrameworkCore;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Reiter „Simulation“ ohne Oberfläche (#805): welcher Spielbericht nach dem Sprung aus dem Spielplan dasteht.</summary>
public class SimulationsViewModelTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sprung_UeberschreibenAbgelehnt_ZeigtDenBerichtDesNeuenSpiels(bool vorherMitBericht)
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        var (vorher, neu) = await ErgebnisseAnlegenAsync(umgebung, vorherMitBericht);
        var seite = await SpielOeffnenAsync(umgebung, instanz, vorher.Id);
        seite.HatProtokoll.Should().Be(vorherMitBericht);
        umgebung.Dialog.BestaetigenAntwort = false;

        seite.Vorauswahl = new VorausgewaehlteSimulation(instanz.Id, neu.TurnierRundeId, neu.Id);
        await seite.InstanzSetzenAsync(instanz);

        umgebung.Dialog.Bestaetigungen.Should().ContainSingle();
        seite.AusgewaehlteSpiel!.Id.Should().Be(neu.Id);
        seite.ProtokollSpielInfo.Should().Be($"{neu.HeimMannschaft!.Name} vs. {neu.AuswaertsMannschaft!.Name}");
        seite.HatProtokoll.Should().BeTrue();
    }

    /// <summary>Zwei Spiele der Gruppenphase; das zweite hat immer ein Ergebnis, das erste auf Wunsch.</summary>
    private static async Task<(Spiel Vorher, Spiel Neu)> ErgebnisseAnlegenAsync(ViewModelUmgebung umgebung, bool auchVorher)
    {
        var spiele = await umgebung.Kontext.Spiele
            .Include(s => s.HeimMannschaft).Include(s => s.AuswaertsMannschaft)
            .Where(s => s.TurnierRunde!.Name == GRUPPENPHASE)
            .OrderBy(s => s.Spielnummer).Take(2).ToListAsync();
        var simulation = umgebung.Erzeugen<SimulationsService>();
        if (auchVorher) await simulation.SpielSimulierenAsync(spiele[0].Id);
        await simulation.SpielSimulierenAsync(spiele[1].Id);
        return (spiele[0], spiele[1]);
    }

    private static async Task<SimulationsViewModel> SpielOeffnenAsync(
        ViewModelUmgebung umgebung, TurnierInstanz instanz, int spielId)
    {
        var seite = umgebung.Erzeugen<SimulationsViewModel>();
        await seite.InstanzSetzenAsync(instanz);
        seite.AusgewaehlteRunde = seite.Runden.Single(r => r.Name == GRUPPENPHASE);
        await AbwartenAsync(seite);
        seite.AusgewaehlteSpiel = seite.Spiele.Single(s => s.Id == spielId);
        await AbwartenAsync(seite);
        return seite;
    }

    /// <summary>Wartet, bis die angestoßenen Ladevorgänge den DbContext-Schutz wieder freigegeben haben.</summary>
    private static async Task AbwartenAsync(SimulationsViewModel seite)
    {
        using var schutz = await seite.DbContextSchutz.BetretenAsync();
    }
}
