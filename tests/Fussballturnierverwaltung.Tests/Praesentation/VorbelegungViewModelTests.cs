using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Repositories;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;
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
            belegung.AufNaechstenFreienPlatz(belegung.VerfuegbarerTeilnehmer(platzhalter)!);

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
            belegung.AufNaechstenFreienPlatz(belegung.VerfuegbarerTeilnehmer(platzhalter)!);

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

    [Fact]
    public async Task Entfernen_NachDemAbschliessen_AendertNichts()
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        await VorbelegungAbschliessenAsync(umgebung, instanz);
        var vm = umgebung.Erzeugen<VorbelegungViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        vm.AusgewaehlteRunde = vm.Runden.Single();
        var belegung = vm.Workspace!.Belegung;

        belegung.Entfernen(belegung.KoPaarungen[0].HeimSlot);

        Plaetze(belegung).Should().Equal(KreuzPaarungen);
        Verfuegbar(belegung).Should().BeEmpty();
    }

    [Fact]
    public void PlatzierenUndEntfernen_AufPlatzEinesAltenRasters_AendertNichts()
    {
        var belegung = LeereKoBelegung("A", "B");
        var alterPlatz = belegung.KoPaarungen[0].HeimSlot;
        belegung.LeerAufbauen([TeilnehmerAnzeige.AusPlatzhalter("A"), TeilnehmerAnzeige.AusPlatzhalter("B")], 2);

        belegung.Platzieren(belegung.VerfuegbarerTeilnehmer("A")!, alterPlatz);

        Verfuegbar(belegung).Should().Equal("A", "B");
        alterPlatz.IstLeer.Should().BeTrue();
    }

    [Fact]
    public void Platz_ZeigtDenselbenNamenWieDieListe()
    {
        var belegung = LeereKoBelegung("A", "B");
        var team = TeilnehmerAnzeige.AusPlatzhalter("1. Gruppe A").MitPlatzhalterText(_ => "1. Gruppe 1");
        belegung.LeerAufbauen([team, TeilnehmerAnzeige.AusPlatzhalter("B")], 2);

        belegung.Platzieren(team, belegung.KoPaarungen[0].HeimSlot);

        belegung.KoPaarungen[0].HeimSlot.AnzeigeName.Should().Be("1. Gruppe 1");
    }

    [Fact]
    public void Entfernen_IstNurFuerBesetztePlaetzeEinerOffenenRundeAngeboten()
    {
        var belegung = LeereKoBelegung("A", "B");
        var platz = belegung.KoPaarungen[0].HeimSlot;
        belegung.IstBearbeitbar.Should().BeTrue();
        belegung.KannEntfernen(platz).Should().BeFalse("der Platz ist frei");

        belegung.AufNaechstenFreienPlatz(belegung.VerfuegbarerTeilnehmer("A")!).Should().BeTrue();

        belegung.KannEntfernen(platz).Should().BeTrue();
        platz.EntfernenText.Should().Be("'A' entfernen");
        belegung.AbgeschlossenAufbauen([], 2);
        belegung.IstBearbeitbar.Should().BeFalse();
        belegung.KannEntfernen(belegung.KoPaarungen[0].HeimSlot).Should().BeFalse();
    }

    [Fact]
    public void Platzieren_AufBesetztenPlatzBeiAktivemFilter_LegtDenVerdraengtenAnSeineStelleZurueck()
    {
        var belegung = LeereKoBelegung("Alpha", "Beta", "Gamma", "Delta");
        var platz = belegung.KoPaarungen[0].HeimSlot;
        belegung.Platzieren(belegung.VerfuegbarerTeilnehmer("Beta")!, platz);
        belegung.Filter.TeilnehmerFilter = "a";

        belegung.Platzieren(belegung.VerfuegbarerTeilnehmer("Delta")!, platz);

        platz.AnzeigeName.Should().Be("Delta");
        Verfuegbar(belegung).Should().Equal("Alpha", "Beta", "Gamma");
    }

    [Fact]
    public async Task BegonneneVorbelegung_WarntVorDemSchliessen_AberNichtAlsUngespeichert()
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        umgebung.Erzeugen<AusgewaehlteTurnierInstanzService>().TurnierInstanzId = instanz.Id;
        var seite = umgebung.Erzeugen<TurnierlisteViewModel>();
        await seite.AktivierenAsync();
        var vm = seite.VorbelegungVm;
        vm.AusgewaehlteRunde = vm.Runden.Single();
        await seite.TabKoordinator.SequenziellMitDbContextSchutzAsync(() => Task.CompletedTask);
        seite.HatVerlierbareEingaben.Should().BeFalse("noch nichts platziert");
        var gemeldet = 0;
        seite.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(seite.HatVerlierbareEingaben)) gemeldet++; };
        var belegung = vm.Workspace!.Belegung;

        belegung.AufNaechstenFreienPlatz(belegung.VerfuegbarerTeilnehmer(KreuzPaarungen[0])!);

        seite.HatVerlierbareEingaben.Should().BeTrue();
        seite.HatUngespeicherteAenderungen.Should().BeFalse("die Rückfrage dazu stellt die Vorbelegung selbst");
        gemeldet.Should().BePositive();

        belegung.Entfernen(belegung.KoPaarungen[0].HeimSlot);

        seite.HatVerlierbareEingaben.Should().BeFalse();
    }

    /// <summary>#855: Im Browser können weitere Pfeiltasten ankommen, bevor die Rückfrage gezeichnet ist. Jede fragte
    /// sonst erneut, und je nach Antwortreihenfolge passten Liste und Arbeitsbereich nicht zusammen.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Rundenwechsel_BeiOffenerRueckfrage_FragtNichtErneut(bool antwort)
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        var vm = umgebung.Erzeugen<VorbelegungViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        var begonnen = vm.Runden.Single();
        vm.AusgewaehlteRunde = begonnen;
        VorbelegungWorkspace workspace;
        using (await vm.DbContextSchutz.BetretenAsync())
            workspace = vm.Workspace!;
        workspace.Belegung.AufNaechstenFreienPlatz(workspace.Belegung.VerfuegbarerTeilnehmer(KreuzPaarungen[0])!);
        var naechste = new RundenVorbelegungsEintrag { Runde = begonnen.Runde };
        var uebernaechste = new RundenVorbelegungsEintrag { Runde = begonnen.Runde };
        vm.Runden.Add(naechste);
        vm.Runden.Add(uebernaechste);
        umgebung.Dialog.OffeneBestaetigung = new TaskCompletionSource<bool>();

        vm.AusgewaehlteRunde = naechste;
        vm.AusgewaehlteRunde = uebernaechste;

        umgebung.Dialog.Bestaetigungen.Should().ContainSingle();
        vm.AusgewaehlteRunde.Should().BeSameAs(naechste);

        umgebung.Dialog.OffeneBestaetigung.SetResult(antwort);

        vm.AusgewaehlteRunde.Should().BeSameAs(antwort ? naechste : begonnen);
        vm.Workspace.Should().BeSameAs(antwort ? null : workspace);
    }

    [Fact]
    public async Task Laden_VonTurnierUndRunde_IstErkennbar()
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        var vm = umgebung.Erzeugen<VorbelegungViewModel>();
        List<bool> turnierLaden = [];
        vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(vm.IstLadend)) turnierLaden.Add(vm.IstLadend); };

        await vm.InstanzSetzenAsync(instanz);

        turnierLaden.Should().Equal(true, false);
        using (await vm.DbContextSchutz.BetretenAsync())
        {
            vm.AusgewaehlteRunde = vm.Runden.Single();
            vm.Workspace!.IstLadend.Should().BeTrue("das Laden wartet noch");
        }
        using (await vm.DbContextSchutz.BetretenAsync())
            vm.Workspace.IstLadend.Should().BeFalse();
    }

    [Theory]
    [InlineData(typeof(ITurnierInstanzRepository))]
    [InlineData(typeof(IAuslosungRepository))]
    public async Task Turnierwechsel_MitGescheitertemLaden_ZeigtNurDieMeldung(Type ausfallend)
    {
        var scheitert = false;
        using var umgebung = new ViewModelUmgebung(dienste =>
        {
            if (ausfallend == typeof(ITurnierInstanzRepository))
                dienste.AddScoped(sp => AusfallendeAbfrage.Umschaltbar<ITurnierInstanzRepository>(
                    ActivatorUtilities.CreateInstance<TurnierInstanzRepository>(sp), () => scheitert));
            else
                dienste.AddScoped(sp => AusfallendeAbfrage.Umschaltbar<IAuslosungRepository>(
                    ActivatorUtilities.CreateInstance<AuslosungRepository>(sp), () => scheitert));
        });
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        umgebung.Vorbereiten(ctx => Turnier(ctx, name: "Anderes Turnier"));
        var anderes = umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == "Anderes Turnier");
        var vm = umgebung.Erzeugen<VorbelegungViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        vm.AusgewaehlteRunde = vm.Runden.Single();
        using (await vm.DbContextSchutz.BetretenAsync())
            vm.Workspace.Should().NotBeNull();
        scheitert = true;

        await vm.InstanzSetzenAsync(anderes);

        vm.Fehlermeldung.Should().Be(Nutzermeldung.UNERWARTET);
        vm.Runden.Should().BeEmpty();
        vm.AusgewaehlteRunde.Should().BeNull();
        vm.Workspace.Should().BeNull();
        vm.RibbonZusatzGruppen.Should().BeEmpty();
        vm.HatKeineRunden.Should().BeFalse("über das Turnier ist nichts bekannt");
        vm.HatKeineFestVorgegebenenRunden.Should().BeFalse();
        vm.ZeigtRundenBereich.Should().BeFalse();

        scheitert = false;
        await vm.InstanzSetzenAsync(instanz);

        vm.Fehlermeldung.Should().BeNull();
        vm.ZeigtRundenBereich.Should().BeTrue();
        vm.Runden.Should().ContainSingle();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Zuruecksetzen_MitEingetragenemErgebnis_FragtNach(bool antwort)
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        await VorbelegungAbschliessenAsync(umgebung, instanz);
        umgebung.Vorbereiten(ctx => ctx.Spiele.First(s => s.TurnierRunde!.Name == HALBFINALE).Ergebnis =
            new SpielErgebnis { HeimToreRegulaer = 1 });
        umgebung.Dialog.BestaetigenAntwort = antwort;
        var workspace = await RundeOeffnenAsync(umgebung, instanz);

        await workspace.ZuruecksetzenCommand.ExecuteAsync(null);

        umgebung.Dialog.Bestaetigungen.Should().ContainSingle().Which.Titel.Should().Be("Vorbelegung zurücksetzen");
        workspace.IstAbgeschlossen.Should().Be(!antwort);
    }

    [Fact]
    public async Task Zuruecksetzen_OhneBetroffeneDaten_FragtNicht()
    {
        using var umgebung = new ViewModelUmgebung();
        var instanz = await VorbelegbaresTurnierAsync(umgebung);
        await VorbelegungAbschliessenAsync(umgebung, instanz);
        var workspace = await RundeOeffnenAsync(umgebung, instanz);

        await workspace.ZuruecksetzenCommand.ExecuteAsync(null);

        umgebung.Dialog.Bestaetigungen.Should().BeEmpty();
        workspace.IstAbgeschlossen.Should().BeFalse();
    }

    private static async Task<VorbelegungWorkspace> RundeOeffnenAsync(ViewModelUmgebung umgebung, TurnierInstanz instanz)
    {
        var vm = umgebung.Erzeugen<VorbelegungViewModel>();
        await vm.InstanzSetzenAsync(instanz);
        vm.AusgewaehlteRunde = vm.Runden.Single();
        using (await vm.DbContextSchutz.BetretenAsync())
            return vm.Workspace!;
    }

    private static Platzbelegung LeereKoBelegung(params string[] namen)
    {
        var belegung = new Platzbelegung(Rundenart.KoRunde, null, regelWirkt: _ => false);
        belegung.LeerAufbauen([.. namen.Select(TeilnehmerAnzeige.AusPlatzhalter)], namen.Length);
        return belegung;
    }

    private static List<string?> Plaetze(Platzbelegung belegung) =>
        [.. belegung.KoPaarungen.SelectMany(p => new[] { p.HeimSlot.Team?.Name, p.AuswaertsSlot.Team?.Name })];

    private static List<string> Verfuegbar(Platzbelegung belegung) =>
        [.. belegung.VerfuegbareTeilnehmerGefiltert.Select(t => t.Name)];
}
