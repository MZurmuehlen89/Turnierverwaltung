using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#836: Scheitert das Laden beim Turnierwechsel, steht in der Turnierdurchführung neben der Meldung nichts
/// vom vorigen Turnier.</summary>
public class LadefehlerDurchfuehrungTests
{
    private const string ANDERES = "Anderes Turnier";

    private bool _scheitert;

    [Theory]
    [InlineData(typeof(ITurnierInstanzRepository), false)]
    [InlineData(typeof(ISpielRepository), false)]
    [InlineData(typeof(ITurnierInstanzRepository), true)]
    public async Task Spielplan_NachGescheitertemWechsel_ZeigtNichtsVomVorigenTurnier(Type ausfallend, bool mannschaftsansicht)
    {
        using var umgebung = Umgebung(ausfallend);
        var (instanz, anderes) = await ZweiTurniereAsync(umgebung);
        var vm = umgebung.Erzeugen<SpielplanViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Name == GRUPPENPHASE);
        await AbwartenAsync(vm.DbContextSchutz);
        vm.AusgewaehlteSpiel = vm.Spiele[0];
        await AbwartenAsync(vm.DbContextSchutz);
        if (mannschaftsansicht) await vm.MannschaftsSpieleZeigenAsync(umgebung.Kontext.Mannschaften.First().Id);
        vm.AktualisiereMehrfachAuswahl(vm.Spiele.Take(2));
        _scheitert = true;

        await vm.InstanzSetzenAsync(anderes);
        await AbwartenAsync(vm.DbContextSchutz);

        vm.Fehlermeldung.Should().Be(Nutzermeldung.UNERWARTET);
        vm.Runden.Should().BeEmpty();
        vm.Spiele.Should().BeEmpty();
        vm.AusgewaehlteRunde.Should().BeNull();
        vm.AusgewaehlteSpiel.Should().BeNull();
        vm.FormAktiv.Should().BeFalse();
        vm.IstMannschaftsansicht.Should().BeFalse();
        vm.NeuBefehl.CanExecute(null).Should().BeFalse();
        vm.Mengen.RundeSimulierenBefehl.CanExecute(null).Should().BeFalse();
        vm.MehrfachAusgewaehlteSpiele.Should().BeEmpty();
        vm.LoeschenBefehl.CanExecute(null).Should().BeFalse();

        _scheitert = false;
        await vm.InstanzSetzenAsync(anderes);

        vm.Fehlermeldung.Should().BeNull();
        vm.Runden.Select(r => r.Name).Should().Equal("Bleibt");
    }

    [Fact]
    public async Task Simulation_NachGescheitertemWechsel_ZeigtNichtsVomVorigenTurnier()
    {
        using var umgebung = Umgebung(typeof(ITurnierInstanzRepository));
        var (instanz, anderes) = await ZweiTurniereAsync(umgebung);
        var vm = umgebung.Erzeugen<SimulationsViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Name == GRUPPENPHASE);
        await AbwartenAsync(vm.DbContextSchutz);
        vm.AusgewaehlteSpiel = vm.Spiele.First(s => s.HatErgebnis);
        await AbwartenAsync(vm.DbContextSchutz);
        vm.Protokoll.Should().NotBeNull();
        _scheitert = true;

        await vm.InstanzSetzenAsync(anderes);
        await AbwartenAsync(vm.DbContextSchutz);

        vm.Fehlermeldung.Should().Be(Nutzermeldung.UNERWARTET);
        vm.Runden.Should().BeEmpty();
        vm.Spiele.Should().BeEmpty();
        vm.AusgewaehlteRunde.Should().BeNull();
        vm.AusgewaehlteSpiel.Should().BeNull();
        vm.Protokoll.Should().BeNull();
        vm.TurnierSpielSimulierenBefehl.CanExecute(null).Should().BeFalse();

        _scheitert = false;
        await vm.InstanzSetzenAsync(anderes);

        vm.Fehlermeldung.Should().BeNull();
        vm.Runden.Select(r => r.Name).Should().Equal("Bleibt");
    }

    [Fact]
    public async Task Statistik_NachGescheitertemWechsel_ZeigtNichtsVomVorigenTurnier()
    {
        using var umgebung = Umgebung(typeof(ISpielRepository));
        var (instanz, anderes) = await ZweiTurniereAsync(umgebung);
        var vm = umgebung.Erzeugen<StatistikViewModel>();
        await vm.InstanzSetzenAsync(instanz, istAktiv: true);
        vm.TurnierSeite.Should().NotBeNull();
        vm.AusgewaehlteAuswertung = vm.Auswertungen.Single(a => a.Art == StatistikAuswertungsart.Tabellenverlauf);
        await AbwartenAsync(vm.TabellenVerlauf.DbContextSchutz);
        vm.TabellenVerlauf.Verlauf.Should().NotBeNull();
        _scheitert = true;

        await vm.InstanzSetzenAsync(anderes, istAktiv: true);

        vm.Fehlermeldung.Should().Be(Nutzermeldung.UNERWARTET);
        vm.TurnierSeite.Should().BeNull();
        vm.TabellenVerlauf.HatRunden.Should().BeFalse();
        vm.TabellenVerlauf.Verlauf.Should().BeNull();
        vm.TabellenVerlauf.Tabellen.ZeigtTabelle.Should().BeFalse();

        _scheitert = false;
        await vm.InstanzSetzenAsync(anderes, istAktiv: true);

        vm.Fehlermeldung.Should().BeNull();
    }

    /// <summary>Die Spiele laden, erst der Tabellenverlauf scheitert (wegen der Punkteübernahme fragt nur er die Übergangsregeln ab).</summary>
    [Fact]
    public async Task Tabellenverlauf_ScheitertNurSeinLaden_ZeigtNichtsVomVorigenTurnier()
    {
        using var umgebung = Umgebung(typeof(IUebergangsregelRepository));
        var (instanz, anderes) = await ZweiTurniereAsync(umgebung);
        var vm = umgebung.Erzeugen<StatistikViewModel>();
        await vm.InstanzSetzenAsync(instanz, istAktiv: true);
        vm.AusgewaehlteAuswertung = vm.Auswertungen.Single(a => a.Art == StatistikAuswertungsart.Tabellenverlauf);
        await AbwartenAsync(vm.TabellenVerlauf.DbContextSchutz);
        vm.TabellenVerlauf.Verlauf.Should().NotBeNull();
        _scheitert = true;

        await vm.InstanzSetzenAsync(anderes, istAktiv: true);

        vm.Fehlermeldung.Should().EndWith(Nutzermeldung.UNERWARTET);
        vm.TabellenVerlauf.Verlauf.Should().BeNull();
        vm.TabellenVerlauf.Tabellen.ZeigtTabelle.Should().BeFalse();
    }

    [Fact]
    public async Task Rundentabellen_ScheiternBeimRundenwechsel_ZeigenNichtsVomVorigenTurnier()
    {
        using var umgebung = Umgebung(typeof(IUebergangsregelRepository));
        await ZweiTurniereAsync(umgebung);
        var vm = umgebung.Erzeugen<RundenTabellenViewModel>();
        var gruppen = umgebung.Kontext.TurnierRunden.Single(r => r.Name == GRUPPENPHASE);
        var liga = umgebung.Kontext.TurnierRunden.Single(r => r.Name == "Bleibt");
        await vm.FokusRundeSetzenAsync(gruppen, [gruppen]);
        vm.HatGruppenTabellenAnzeige.Should().BeTrue();
        _scheitert = true;

        await vm.FokusRundeSetzenAsync(liga, [liga]);

        vm.HatGruppenTabellenAnzeige.Should().BeFalse();
        vm.HatLigaTabelleAnzeige.Should().BeFalse();
    }

    /// <summary>Scheitert ein Reiter, laden die folgenden trotzdem — sonst behielten sie das vorige Turnier.</summary>
    [Theory]
    [InlineData(typeof(IAuslosungRepository))]
    [InlineData(typeof(ITurnierInstanzRepository))]
    [InlineData(typeof(ISpielRepository))]
    public async Task Turnierwechsel_ScheitertEinReiter_BleibtNirgendsDasVorigeTurnier(Type ausfallend)
    {
        using var umgebung = Umgebung(ausfallend);
        var (instanz, anderes) = await ZweiTurniereAsync(umgebung);
        umgebung.Erzeugen<AusgewaehlteTurnierInstanzService>().TurnierInstanzId = instanz.Id;
        var vm = umgebung.Erzeugen<TurnierdurchfuehrungViewModel>();
        await vm.AktivierenAsync();
        var schutz = vm.TabKoordinator.DbContextSchutz;
        var spielplan = vm.SpielplanUndBaumTab.SpielplanVm;
        spielplan.AusgewaehlteRunde = spielplan.Runden.Single(r => r.Name == GRUPPENPHASE);
        await AbwartenAsync(schutz);
        _scheitert = true;

        vm.TabKoordinator.AusgewaehlteInstanz = vm.TabKoordinator.Instanzen.Single(i => i.Id == anderes.Id);
        await AbwartenAsync(schutz);

        spielplan.Runden.Should().NotContain(r => r.Name == GRUPPENPHASE);
        spielplan.Spiele.Should().BeEmpty();
        vm.SpielplanUndBaumTab.TurnierBaumVm.Tabellen.ZeigtTabelle.Should().BeFalse();
        (vm.SpielplanUndBaumTab.FortschrittAnzeige ?? "").Should().NotContain("von 2");
        vm.SimulationTab.Runden.Should().NotContain(r => r.Name == GRUPPENPHASE);
        vm.AuslosungTab.InstanzRunden.Should().NotContain(r => r.Name == GRUPPENPHASE);
    }

    private ViewModelUmgebung Umgebung(Type ausfallend) => new(dienste =>
    {
        if (ausfallend == typeof(ITurnierInstanzRepository))
            Umschaltbar<ITurnierInstanzRepository, TurnierInstanzRepository>(dienste);
        else if (ausfallend == typeof(ISpielRepository))
            Umschaltbar<ISpielRepository, SpielRepository>(dienste);
        else if (ausfallend == typeof(IUebergangsregelRepository))
            Umschaltbar<IUebergangsregelRepository, UebergangsregelRepository>(dienste);
        else
            Umschaltbar<IAuslosungRepository, AuslosungRepository>(dienste);
    });

    private void Umschaltbar<TDienst, TEcht>(IServiceCollection dienste) where TDienst : class where TEcht : class, TDienst =>
        dienste.AddScoped(sp => AusfallendeAbfrage.Umschaltbar<TDienst>(
            ActivatorUtilities.CreateInstance<TEcht>(sp), () => _scheitert));

    /// <summary>Das erste mit ausgeloster Gruppenphase und einem Ergebnis, das zweite mit einer leeren Liga-Runde (mit Tabelle).</summary>
    private static async Task<(TurnierInstanz Erstes, TurnierInstanz Zweites)> ZweiTurniereAsync(ViewModelUmgebung umgebung)
    {
        umgebung.Vorbereiten(ctx => Turnier(ctx, RegelwerkMitVerfahren(ctx, "Zweites"), ANDERES).Runden.Add(new TurnierRunde
        {
            Name = "Bleibt", Reihenfolge = 1, Rundenart = Rundenart.Liga, EingangsMannschaftsanzahl = 4,
            AusgangsMannschaftsanzahl = 1, Punktevortrag = Punktevortrag.Voll
        }));
        var erstes = await VorbelegbaresTurnierAsync(umgebung);
        var spielId = umgebung.Kontext.Spiele.OrderBy(s => s.Spielnummer).First().Id;
        await umgebung.Erzeugen<SimulationsService>().SpielSimulierenAsync(spielId);
        // Mit Runden, wie die Turnierauswahl der App sie liefert.
        return (erstes, umgebung.Kontext.TurnierInstanzen.Include(i => i.Runden).Single(i => i.Name == ANDERES));
    }

    private static async Task AbwartenAsync(DbContextReentrancySchutz schutz)
    {
        using (await schutz.BetretenAsync())
        {
            // nur warten, bis die angestoßenen Ladevorgänge den Schutz wieder freigeben
        }
    }
}
