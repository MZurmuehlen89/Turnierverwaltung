using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Schweizer Rundensteuerung des Spielplans (#513 K4): Fortschritt, Beschriftung und Sperre von „nächste
/// Runde“. Das Generieren selbst prüft <c>SchweizerSystemTests</c>.</summary>
public class SpielplanSchweizerViewModelTests
{
    private const int TEAMS = 8;
    private static readonly int _vorschlag = RundenKonfiguration.VorschlagAnzahlSpieltage(TEAMS);

    /// <param name="spieltage">Je Spieltag zwei Zeichen: <c>x</c> = Spiel abgeschlossen, <c>-</c> = offen.</param>
    [Theory]
    [InlineData("", 0, false)]
    [InlineData("x-", 1, false)]
    [InlineData("xx", 1, true)]
    [InlineData("xx x-", 2, false)]
    [InlineData("-- xx", 2, true)]
    [InlineData("xx xx xx", 3, false)]
    public async Task NaechsteRunde_NurNachVollstaendigemSpieltagUnterDemVorgeschlagenenZiel(
        string spieltage, int aktueller, bool moeglich)
    {
        _vorschlag.Should().Be(3, "davor: darauf sind die Fälle gebaut");
        using var umgebung = new ViewModelUmgebung();

        var vm = await OeffnenAsync(umgebung, spieltage, eigenesZiel: null);

        vm.ZeigtSchweizerRundenSteuerung.Should().BeTrue();
        vm.SchweizerFortschrittsText.Should().Be($"Spieltag {aktueller} von {_vorschlag}");
        vm.NaechsteSchweizerRundeLabel.Should().Be($"Spieltag {aktueller + 1} generieren");
        vm.NaechsteSchweizerRundeBefehl.CanExecute(null).Should().Be(moeglich);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(5, true)]
    public async Task NaechsteRunde_EigenesZielGehtVorDenVorschlag(int eigenesZiel, bool moeglich)
    {
        using var umgebung = new ViewModelUmgebung();

        var vm = await OeffnenAsync(umgebung, "xx", eigenesZiel);

        vm.SchweizerFortschrittsText.Should().Be($"Spieltag 1 von {eigenesZiel}");
        vm.NaechsteSchweizerRundeBefehl.CanExecute(null).Should().Be(moeglich);
    }

    [Fact]
    public async Task Mannschaftsansicht_HatKeineRundensteuerung()
    {
        using var umgebung = new ViewModelUmgebung();
        var vm = await OeffnenAsync(umgebung, "xx", eigenesZiel: null);
        vm.NaechsteSchweizerRundeBefehl.CanExecute(null).Should().BeTrue("davor: in der Rundenansicht möglich");

        await vm.MannschaftsSpieleZeigenAsync(umgebung.Kontext.Mannschaften.OrderBy(m => m.Id).First().Id);

        vm.IstMannschaftsansicht.Should().BeTrue();
        vm.ZeigtSchweizerRundenSteuerung.Should().BeFalse();
        vm.NaechsteSchweizerRundeBefehl.CanExecute(null).Should().BeFalse();
    }

    private static async Task<SpielplanViewModel> OeffnenAsync(ViewModelUmgebung umgebung, string spieltage, int? eigenesZiel)
    {
        umgebung.Vorbereiten(ctx => Anlegen(ctx, spieltage.Split(' ', StringSplitOptions.RemoveEmptyEntries), eigenesZiel));
        var vm = umgebung.Erzeugen<SpielplanViewModel>();
        await vm.InstanzSetzenAsync(umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == TURNIERNAME));
        vm.AusgewaehlteRunde = vm.Runden.Single();
        return vm;
    }

    private static void Anlegen(TurnierverwaltungDbContext ctx, string[] spieltage, int? eigenesZiel)
    {
        var land = new Land { Name = "Land", Verband = new Verband { Name = "Verband", Kurzname = "V" } };
        var teams = Enumerable.Range(1, TEAMS).Select(i => new Mannschaft { Name = $"Team {i}", Land = land }).ToList();
        var turnier = Turnier(ctx);
        var runde = new TurnierRunde
        {
            Name = "Schweizer", Reihenfolge = 1, Rundenart = Rundenart.SchweizerSystem,
            EingangsMannschaftsanzahl = TEAMS, AusgangsMannschaftsanzahl = 4,
            KonfigurationJson = new RundenKonfiguration(eigenesZiel).ZuJson()
        };
        turnier.Runden.Add(runde);
        ctx.Spiele.AddRange(spieltage.SelectMany((ergebnisse, tag) => ergebnisse.Select((zeichen, i) => new Spiel
        {
            TurnierInstanz = turnier, TurnierRunde = runde, Spieltag = tag + 1, Spielnummer = tag * 2 + i + 1,
            HeimMannschaft = teams[i * 2], AuswaertsMannschaft = teams[i * 2 + 1],
            Status = zeichen == 'x' ? SpielStatus.Abgeschlossen : SpielStatus.Geplant
        })));
    }
}
