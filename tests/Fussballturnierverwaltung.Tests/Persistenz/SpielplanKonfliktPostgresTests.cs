using CommunityToolkit.Mvvm.Input;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Tests.Zugaenge;
using Microsoft.EntityFrameworkCore;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Tests.Persistenz;

/// <summary>#656 in Spielplan und Simulation: Ben hat die Seite offen, Anna ändert dasselbe Spiel.</summary>
public sealed class SpielplanKonfliktPostgresTests(PostgresDatenbank datenbank) : IClassFixture<PostgresDatenbank>
{
    private const string FOLGE = " Deine Eingabe ist nicht gespeichert.";
    private static readonly int _gruppenphase = RechteUmgebung.Gruppenphase(Geraete.TURNIER);
    private static readonly int _halbfinale = RechteUmgebung.Halbfinale(Geraete.TURNIER);

    // ── Ergebnis speichern (K2–K4, K7) ─────────────

    [Fact]
    public async Task Konflikt_laesst_die_Eingabe_stehen_und_Neu_laden_zeigt_den_fremden_Stand()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var vm = await SpielplanAsync(geraete.Ben, _gruppenphase);
        await geraete.Anna.EintragenAsync(vm.Formular.SpielId!.Value, 2, 1);

        await SpeichernAsync(vm, 0, 3);

        vm.Konflikt.Text.Should().MatchRegex($"^Anna hat um \\d\\d:\\d\\d bereits 2:1 eingetragen\\.{FOLGE}$");
        vm.Fehlermeldung.Should().BeNull();
        Eingabe(vm).Should().Be("0:3");
        vm.Formular.IsDirty.Should().BeTrue();

        await vm.Konflikt.NeuLadenBefehl.ExecuteAsync(null);

        vm.Konflikt.IstOffen.Should().BeFalse();
        Eingabe(vm).Should().Be("2:1");
        vm.Formular.IsDirty.Should().BeFalse();
        vm.AusgewaehlteSpiel!.ErgebnisText.Should().Be("2:1");
        vm.Protokoll.Untereinander.Should().Contain("von Anna");

        await SpeichernAsync(vm, 4, 4);
        vm.Konflikt.IstOffen.Should().BeFalse("der geladene Stand ist jetzt der gesehene");
        (await GespeichertAsync(vm)).Should().Be("4:4");
    }

    [Fact]
    public async Task Trotzdem_speichern_ueberschreibt_nur_den_gemeldeten_Stand()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var vm = await SpielplanAsync(geraete.Ben, _gruppenphase);
        var spiel = vm.Formular.SpielId!.Value;
        await geraete.Anna.EintragenAsync(spiel, 2, 1);
        await SpeichernAsync(vm, 0, 3);
        await geraete.Anna.EintragenAsync(spiel, 5, 5);

        await vm.Konflikt.TrotzdemSpeichernBefehl.ExecuteAsync(null);
        vm.Konflikt.Text.Should().Contain("bereits 5:5 eingetragen", "Anna hat nach der Meldung erneut gespeichert");
        (await GespeichertAsync(vm)).Should().Be("5:5");

        await vm.Konflikt.TrotzdemSpeichernBefehl.ExecuteAsync(null);
        await AbwartenAsync(vm);
        vm.Konflikt.IstOffen.Should().BeFalse();
        (await GespeichertAsync(vm)).Should().Be("0:3");

        await SpeichernAsync(vm, 1, 3);
        vm.Konflikt.IstOffen.Should().BeFalse("das eigene Speichern ist kein fremder Stand");
        (await GespeichertAsync(vm)).Should().Be("1:3");
    }

    [Fact]
    public async Task Fremd_geloeschtes_Ergebnis_wird_als_geloescht_gemeldet()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var spiel = (await geraete.Anna.SpieleAsync(_gruppenphase))[0].Id;
        await geraete.Anna.EintragenAsync(spiel, 2, 1);
        var vm = await SpielplanAsync(geraete.Ben, _gruppenphase);
        await geraete.Anna.LoeschenAsync(spiel);

        await SpeichernAsync(vm, 0, 3);

        vm.Konflikt.Text.Should().Be("Das Ergebnis wurde inzwischen gelöscht." + FOLGE);
        await vm.Konflikt.NeuLadenBefehl.ExecuteAsync(null);
        vm.AusgewaehlteSpiel!.HatErgebnis.Should().BeFalse();
        vm.Protokoll.HatAngaben.Should().BeFalse();
    }

    [Fact]
    public async Task Geaenderte_Paarung_laesst_nur_Neu_laden_zu()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        await Turnierverlauf.EintragenAsync(geraete.Anna.Erzeugen, Geraete.TURNIER);
        var vm = await SpielplanAsync(geraete.Ben, _halbfinale);
        var bisher = vm.Formular.HeimName;
        await HeimmannschaftTauschenAsync(vm.Formular.SpielId!.Value);

        await SpeichernAsync(vm, 0, 3);

        vm.Konflikt.Text.Should().StartWith("Die Paarung hat sich inzwischen geändert: ").And.EndWith(FOLGE);
        vm.Konflikt.KannTrotzdemSpeichern.Should().BeFalse();
        await vm.Konflikt.NeuLadenBefehl.ExecuteAsync(null);
        vm.Formular.HeimName.Should().NotBe(bisher);
    }

    [Fact]
    public async Task Konflikt_beim_Spielwechsel_haelt_den_Wechsel_auf()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var vm = await SpielplanAsync(geraete.Ben, _gruppenphase);
        var spiel = vm.Formular.SpielId!.Value;
        await geraete.Anna.EintragenAsync(spiel, 2, 1);
        geraete.Ben.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;
        (vm.Formular.HeimToreRegulaer, vm.Formular.AuswaertsToreRegulaer) = ("0", "3");

        vm.AusgewaehlteSpiel = vm.Spiele[1];
        await WartenBisAsync(() => vm.Konflikt.IstOffen);

        await WartenBisAsync(() => vm.AusgewaehlteSpiel?.Id == spiel);
        Eingabe(vm).Should().Be("0:3");
    }

    // ── Einzelnes Löschen und Simulieren (K5, K6) ──

    [Fact]
    public async Task Loeschen_eines_fremd_geaenderten_Ergebnisses_zeigt_den_neuen_Stand_statt_zu_loeschen()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var spiel = (await geraete.Anna.SpieleAsync(_gruppenphase))[0].Id;
        await geraete.Anna.EintragenAsync(spiel, 2, 1);
        var vm = await SpielplanAsync(geraete.Ben, _gruppenphase);
        await geraete.Anna.EintragenAsync(spiel, 7, 1);
        geraete.Ben.Dialog.BestaetigenAntwort = true;

        await AusfuehrenAsync(vm.LoeschenBefehl);

        vm.Fehlermeldung.Should().MatchRegex("^Anna hat um .* bereits 7:1 eingetragen\\. Es wurde nichts geändert\\.$");
        Eingabe(vm).Should().Be("7:1");
        (await GespeichertAsync(vm)).Should().Be("7:1");
    }

    [Fact]
    public async Task Einzelnes_Simulieren_ueberschreibt_kein_fremdes_Ergebnis_und_sagt_es()
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var vm = await SpielplanAsync(geraete.Ben, _gruppenphase);
        await geraete.Anna.EintragenAsync(vm.Formular.SpielId!.Value, 2, 1);

        vm.AktualisiereMehrfachAuswahl([vm.AusgewaehlteSpiel!]);

        await AusfuehrenAsync(vm.Mengen.SpielSimulierenBefehl);

        vm.Fehlermeldung.Should().MatchRegex("^Anna hat um .* bereits 2:1 eingetragen\\. Es wurde nichts geändert\\.$");
        (await GespeichertAsync(vm)).Should().Be("2:1");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reiter_Simulation_laesst_fremd_Geaendertes_stehen(bool simulieren)
    {
        using var geraete = await Geraete.ErstellenAsync(datenbank);
        var spiel = (await geraete.Anna.SpieleAsync(_gruppenphase))[0].Id;
        await geraete.Anna.EintragenAsync(spiel, 2, 1);
        geraete.Ben.Dialog.BestaetigenAntwort = true;
        var seite = geraete.Ben.Erzeugen<SimulationsViewModel>();
        seite.Vorauswahl = new(Geraete.TURNIER, _gruppenphase, spiel, NurAnzeigen: true);
        await seite.InstanzSetzenAsync(await TurnierAsync(geraete.Ben));
        await geraete.Anna.EintragenAsync(spiel, 7, 1);

        await AusfuehrenAsync(simulieren ? seite.TurnierSpielSimulierenBefehl : seite.ErgebnisZuruecksetzenBefehl);

        seite.Fehlermeldung.Should().MatchRegex("^Anna hat um .* bereits 7:1 eingetragen\\. Es wurde nichts geändert\\.$");
        seite.AusgewaehlteSpiel!.ErgebnisText.Should().Be("7:1");
        seite.HatProtokoll.Should().BeTrue();
    }

    // ── Hilfen ─────────────────────────────────────

    private static async Task<Domain.Entitaeten.Turniere.TurnierInstanz> TurnierAsync(ViewModelUmgebung geraet) =>
        (await geraet.Erzeugen<TurnierInstanzService>().FindenNachIdMitRundenAsync(Geraete.TURNIER))!;

    /// <summary>Der Spielplan mit dem ersten Spiel der Runde im Formular.</summary>
    private static async Task<SpielplanViewModel> SpielplanAsync(ViewModelUmgebung geraet, int runde)
    {
        var vm = geraet.Erzeugen<SpielplanViewModel>();
        await vm.InstanzSetzenAsync(await TurnierAsync(geraet));
        vm.AusgewaehlteRunde = vm.Runden.Single(r => r.Id == runde);
        await AbwartenAsync(vm);
        vm.AusgewaehlteSpiel = vm.Spiele.OrderBy(s => s.Spielnummer).First();
        await AbwartenAsync(vm);
        vm.FormAktiv.Should().BeTrue();
        return vm;
    }

    private static async Task SpeichernAsync(SpielplanViewModel vm, int heim, int auswaerts)
    {
        (vm.Formular.HeimToreRegulaer, vm.Formular.AuswaertsToreRegulaer) = ($"{heim}", $"{auswaerts}");
        await AusfuehrenAsync(vm.SpeichernBefehl);
        await AbwartenAsync(vm);
    }

    private static Task AusfuehrenAsync(ICommand? befehl)
    {
        befehl!.CanExecute(null).Should().BeTrue();
        return ((IAsyncRelayCommand)befehl).ExecuteAsync(null);
    }

    /// <summary>Wartet, bis die angestoßenen Ladevorgänge den DbContext-Schutz wieder freigegeben haben.</summary>
    private static async Task AbwartenAsync(SpielplanViewModel vm)
    {
        using var schutz = await vm.DbContextSchutz.BetretenAsync();
    }

    private static async Task WartenBisAsync(Func<bool> bedingung)
    {
        for (int i = 0; i < 100 && !bedingung(); i++) await Task.Delay(50, TestContext.Current.CancellationToken);
        bedingung().Should().BeTrue();
    }

    private static string Eingabe(SpielplanViewModel vm) => $"{vm.Formular.HeimToreRegulaer}:{vm.Formular.AuswaertsToreRegulaer}";

    private async Task<string> GespeichertAsync(SpielplanViewModel vm)
    {
        await using var context = datenbank.NeuerContext();
        var ergebnis = await context.SpielErgebnisse.SingleAsync(
            e => e.SpielId == vm.Formular.SpielId, TestContext.Current.CancellationToken);
        return $"{ergebnis.HeimToreRegulaer}:{ergebnis.AuswaertsToreRegulaer}";
    }

    private async Task HeimmannschaftTauschenAsync(int spielId)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var context = datenbank.NeuerContext();
        var spiel = await context.Spiele.SingleAsync(s => s.Id == spielId, ct);
        spiel.HeimMannschaftId = await context.Mannschaften
            .Where(m => m.Id != spiel.HeimMannschaftId && m.Id != spiel.AuswaertsMannschaftId).Select(m => m.Id).FirstAsync(ct);
        await context.SaveChangesAsync(ct);
    }
}
