using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Was die Auslosung für das Web braucht (#801, #802): TV-Modus, Ladezustand, Verlustschutz, Bearbeitbarkeit
/// und die Regeln, die vorher im WinUI-Code-Behind standen.</summary>
public class AuslosungViewModelTests
{
    private const string TV_MODUS = "Befehlsleiste.TvModus";

    // ── TV-Modus und Ziehung von Hand anbieten ──────────────────────────────────

    [Fact]
    public async Task NachToepfen_BietetDenTvModus()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung);
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();

        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);

        RibbonKennungen(viewModel).Should().Contain(TV_MODUS);
        viewModel.AuslosungMitTvModusAusfuehrenCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task Manuell_IstDurchfuehrbar_OhneTvModus()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung, Auslosungsart.Manuell);
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();

        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);

        viewModel.AuslosungAusfuehrenCommand.CanExecute(null).Should().BeTrue();
        RibbonKennungen(viewModel).Should().NotContain(TV_MODUS, "die Ziehung von Hand ist selbst die Ziehung");
        viewModel.AuslosungMitTvModusAusfuehrenCommand.CanExecute(null).Should().BeFalse();
        viewModel.AuslosungMitTvModusManuellAusfuehrenCommand.CanExecute(null).Should().BeFalse();
    }

    // ── K5: Verschieben zwischen Verfügbar-Liste und Töpfen ─────────────────────

    [Fact]
    public async Task Verschieben_LegtInDenTopf_WechseltIhnUndNimmtHeraus()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung);
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();
        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);
        var bereich = viewModel.Arbeitsbereich;
        var (topf1, topf2) = (bereich.Lostoepfe[0], bereich.Lostoepfe[1]);
        var team = bereich.VerfuegbareTeilnehmer[0];

        await bereich.VerschiebenAsync([team], vonTopfId: null, topf1.Id);
        topf1.Teilnehmer.Should().ContainSingle(t => t.MannschaftId == team.MannschaftId);

        await bereich.VerschiebenAsync([.. topf1.Teilnehmer], topf1.Id, topf2.Id);
        topf1.Teilnehmer.Should().BeEmpty();

        await bereich.VerschiebenAsync([.. topf2.Teilnehmer], topf2.Id, nachTopfId: null);
        topf2.Teilnehmer.Should().BeEmpty();
        bereich.VerfuegbareTeilnehmer.Should().Contain(t => t.MannschaftId == team.MannschaftId);
    }

    // ── Obergrenze der Lostöpfe (#862) ──────────────────────────────────────────

    [Fact]
    public async Task ZuVieleLostoepfe_ImNeuFormular_SperrenDasSpeichern()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung);
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();
        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);
        viewModel.NeuCommand.Execute(null);
        await AuslosungTestaufbau.AbwartenAsync(viewModel);
        viewModel.NeuFormular.Runde = turnier.Runden.First(); // die belegte Runde genügt für die Sperre
        viewModel.NeuFormular.Auslosungsart = Auslosungsart.NachToepfen;

        viewModel.NeuFormular.AnzahlLostoepfe = 33;

        viewModel.NeuFormular.LostoepfeMeldungen.Should().ContainSingle();
        viewModel.SpeichernCommand.CanExecute(null).Should().BeFalse("sonst bliebe eine Auslosung ohne Töpfe zurück");
        viewModel.NeuFormular.AnzahlLostoepfe = 32;
        viewModel.NeuFormular.LostoepfeMeldungen.Should().BeEmpty();
        viewModel.SpeichernCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task ZuVieleLostoepfe_InDenKopfdaten_SperrenDasSpeichern()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung);
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();
        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);

        viewModel.DetailAnzahlLostoepfe = 33;

        viewModel.DetailLostoepfeMeldungen.Should().ContainSingle();
        viewModel.SpeichernCommand.CanExecute(null).Should().BeFalse();
    }

    // ── K6: Freilos ─────────────────────────────────────────────────────────────

    [Fact]
    public void Freilos_HeisstImPaarungsergebnisSo()
    {
        var verein = new Mannschaft { Id = 1, Name = "Verein A" };
        var auslosung = new Auslosung { Name = "Achtelfinale" };
        auslosung.Ergebnisse.Add(new AuslosungsErgebnis
        {
            PaarungsNummer = 1, HeimMannschaftId = verein.Id, HeimMannschaft = verein, IstFreilos = true,
        });
        var ergebnis = new AuslosungsErgebnisViewModel();

        ergebnis.Zeigen(auslosung, Qualifikanten.Keine, []);

        ergebnis.ErgebnisseAnzeige.Should().ContainSingle().Which.AuswaertsName.Should().Be("Freilos");
    }

    // ── K2: Laden ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task TurnierSetzen_ZeigtWaehrendDesLadensNieDenHinweis()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung);
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();
        (bool Ladend, bool Hinweis)? waehrend = null;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AuslosungViewModel.KeinTurnierGewaehlt))
                waehrend = (viewModel.IstLadend, viewModel.ZeigtHinweis);
        };

        await viewModel.InstanzSetzenAsync(turnier);

        waehrend.Should().Be((true, false));
        viewModel.IstLadend.Should().BeFalse();
        viewModel.ZeigtHinweis.Should().BeTrue("ohne gewählte Auslosung steht der Hinweis wieder da");
    }

    [Fact]
    public async Task AuslosungWaehlen_ZeigtBisZumGeladenenDetailDenLadezustand()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung);
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();
        await viewModel.InstanzSetzenAsync(turnier);

        using (await viewModel.DbContextSchutz.BetretenAsync())
        {
            viewModel.AusgewaehlteAuslosung = viewModel.Auslosungen.Single();
            viewModel.IstLadend.Should().BeTrue("das Laden wartet noch");
            viewModel.ZeigtHinweis.Should().BeFalse();
        }
        await AuslosungTestaufbau.AbwartenAsync(viewModel);

        viewModel.IstLadend.Should().BeFalse();
        viewModel.DetailAktiv.Should().BeTrue();
    }

    [Fact]
    public async Task Durchfuehrung_IstBisNachDemAktivierenLadend()
    {
        using var umgebung = new ViewModelUmgebung();
        var durchfuehrung = umgebung.Erzeugen<TurnierdurchfuehrungViewModel>();
        durchfuehrung.IstLadend.Should().BeTrue("die Seite zeigt nie „Kein Turnier gewählt“, bevor geladen ist");

        await durchfuehrung.AktivierenAsync();

        durchfuehrung.IstLadend.Should().BeFalse();
    }

    // ── K7: abgebrochene Auslosung ──────────────────────────────────────────────

    [Fact]
    public async Task Abgebrochen_ZeigtKopfUndToepfe_UndBietetKeineAktionAn()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, auslosung) = await AuslosungTestaufbau.AnlegenAsync(umgebung);
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();
        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);
        var topf = viewModel.Arbeitsbereich.Lostoepfe[0];
        await viewModel.Arbeitsbereich.TeilnehmerZuTopfHinzufuegenAsync(topf.Id, viewModel.Arbeitsbereich.VerfuegbareTeilnehmer[0]);
        var gespeichert = umgebung.Kontext.Auslosungen.Single(a => a.Id == auslosung.Id);
        gespeichert.Status = AuslosungsStatus.Abgebrochen;
        await umgebung.Kontext.SaveChangesAsync(TestContext.Current.CancellationToken);
        var neu = umgebung.Erzeugen<AuslosungViewModel>();

        await AuslosungTestaufbau.OeffnenAsync(neu, turnier);

        neu.AuslosungKopfzeile.Should().Contain("Abgebrochen");
        neu.ZeigeVorbereitung.Should().BeTrue("die Töpfe bleiben lesbar");
        neu.Arbeitsbereich.Lostoepfe.SelectMany(l => l.Teilnehmer).Should().ContainSingle();
        neu.Arbeitsbereich.Bearbeitbar.Should().BeFalse();
        neu.ZeigeBasisdaten.Should().BeFalse();
        neu.AuslosungAusfuehrenCommand.CanExecute(null).Should().BeFalse();
        neu.AuslosungZuruecksetzenCommand.CanExecute(null).Should().BeFalse();
        neu.Arbeitsbereich.TopfLeerenCommand.CanExecute(neu.Arbeitsbereich.Lostoepfe[0]).Should().BeFalse();
        neu.Arbeitsbereich.AlleToepfeZuruecksetzenCommand.CanExecute(null).Should().BeFalse();
        neu.Arbeitsbereich.LostoepfeAutomatischBefuellenCommand.CanExecute(null).Should().BeFalse();
    }

    // ── Topfraster (#468) ───────────────────────────────────────────────────────

    [Fact]
    public async Task NeueAuslosungEinerRundeMitTopfraster_LegtDieToepfeNachDemRasterAn()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung);
        var raster = new Topfraster(
            [.. Enumerable.Range(1, 8).Select(i => new[] { $"Platz {2 * i - 1} (Liga)", $"Platz {2 * i} (Liga)" })]);
        // Vor der Gruppenphase: Eine Folgerunde bietet „Neu“ erst an, wenn die Qualifikanten feststehen (#483).
        var runde = new TurnierRunde
        {
            TurnierInstanzId = turnier.Id, Name = "Playoff-Runde", Reihenfolge = 0, Rundenart = Rundenart.KoRunde,
            EingangsMannschaftsanzahl = 16, AusgangsMannschaftsanzahl = 8, TopfrasterJson = raster.ZuJson(),
            VorgegebeneAuslosungsart = Auslosungsart.NachToepfen,
        };
        umgebung.Kontext.TurnierRunden.Add(runde);
        await umgebung.Kontext.SaveChangesAsync();
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();
        await viewModel.InstanzSetzenAsync(turnier);
        await viewModel.NeuCommand.ExecuteAsync(null);

        viewModel.NeuFormular.Runde = runde;

        viewModel.NeuFormular.AnzahlLostoepfe.Should().Be(8);
        await viewModel.SpeichernCommand.ExecuteAsync(null);
        await AuslosungTestaufbau.AbwartenAsync(viewModel);
        viewModel.Fehlermeldung.Should().BeNullOrEmpty();
        viewModel.Arbeitsbereich.Lostoepfe.Should().HaveCount(8).And.OnlyContain(t => t.Teilnehmer.Count == 2);
    }

    // ── K9: kein stiller Verlust ────────────────────────────────────────────────

    [Fact]
    public async Task GeaenderterPool_IstVerlierbar_UndWirdGemeldet()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung, quote: true);
        var durchfuehrung = umgebung.Erzeugen<TurnierdurchfuehrungViewModel>();
        var viewModel = durchfuehrung.AuslosungTab;
        await viewModel.RanglistenLadenAsync();
        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);
        viewModel.Teilnehmerpool.Aktiv.Should().BeTrue("das Turnier hat eine Quote");
        durchfuehrung.HatVerlierbareEingaben.Should().BeFalse();
        var gemeldet = new List<string?>();
        durchfuehrung.PropertyChanged += (_, e) => gemeldet.Add(e.PropertyName);
        var imPool = viewModel.Teilnehmerpool.Gruppen.SelectMany(g => g).First().Teilnehmer;

        await viewModel.Teilnehmerpool.HerausnehmenAsync([imPool]);

        durchfuehrung.HatVerlierbareEingaben.Should().BeTrue();
        gemeldet.Should().Contain(nameof(TurnierdurchfuehrungViewModel.HatVerlierbareEingaben));
    }

    [Fact]
    public async Task BegonneneHandziehung_IstVerlierbar_BisSieZurueckgenommenOderAbgebrochenIst()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung, Auslosungsart.Manuell);
        var durchfuehrung = umgebung.Erzeugen<TurnierdurchfuehrungViewModel>();
        var viewModel = durchfuehrung.AuslosungTab;
        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);
        await AuslosungTestaufbau.ToepfeFuellenAsync(viewModel);
        await viewModel.AuslosungAusfuehrenCommand.ExecuteAsync(null);
        viewModel.HandZiehung.Laeuft.Should().BeTrue(viewModel.Fehlermeldung);
        var gemeldet = new List<bool>();
        durchfuehrung.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TurnierdurchfuehrungViewModel.HatVerlierbareEingaben))
                gemeldet.Add(durchfuehrung.HatVerlierbareEingaben);
        };
        durchfuehrung.HatVerlierbareEingaben.Should().BeFalse("vor dem ersten Zug geht nichts verloren");

        ErstesTeamZiehen(viewModel);
        durchfuehrung.HatVerlierbareEingaben.Should().BeTrue();
        gemeldet.Should().EndWith(true);

        viewModel.HandZiehung.ZuruecknehmenCommand.Execute(null);
        durchfuehrung.HatVerlierbareEingaben.Should().BeFalse();
        gemeldet.Should().EndWith(false);

        ErstesTeamZiehen(viewModel);
        umgebung.Dialog.BestaetigenAntwort = true;
        await viewModel.HandZiehungAbbrechenCommand.ExecuteAsync(null);
        viewModel.HandZiehung.Laeuft.Should().BeFalse("die Rückfrage ist bejaht");
        durchfuehrung.HatVerlierbareEingaben.Should().BeFalse();
        gemeldet.Should().EndWith(false);
    }

    // #858: Auf dem CI-Runner brach das Neuladen nach dem Abschließen ab, und nichts im Log nannte den Grund.
    [Fact]
    public async Task HandziehungAbschliessen_ScheitertDieAnzeige_StehtDieAusnahmeImLog()
    {
        var protokoll = new FehlerProtokoll();
        using var umgebung = new ViewModelUmgebung(d => d.AddSingleton<ILogger<AuslosungViewModel>>(protokoll));
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung, Auslosungsart.Manuell);
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();
        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);
        await AuslosungTestaufbau.ToepfeFuellenAsync(viewModel);
        await viewModel.AuslosungAusfuehrenCommand.ExecuteAsync(null);
        ZuEndeZiehen(viewModel);
        viewModel.HandZiehung.IstFertig.Should().BeTrue();
        var fehler = new InvalidOperationException("Bindung gescheitert");
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AuslosungViewModel.IstAbgeschlossen)) throw fehler;
        };

        await viewModel.HandZiehungAbschliessenCommand.ExecuteAsync(null);

        viewModel.Fehlermeldung.Should().Be(Nutzermeldung.UNERWARTET);
        protokoll.Fehler.Should().Equal(fehler);
    }

    // ── Regeln aus dem Code-Behind ──────────────────────────────────────────────

    [Fact]
    public async Task InErstenTopf_LegtInDenTopfMitDerKleinstenReihenfolge()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung);
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();
        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);
        var team = viewModel.Arbeitsbereich.VerfuegbareTeilnehmer[0];

        await viewModel.Arbeitsbereich.InErstenTopfAsync([team]);

        var erster = viewModel.Arbeitsbereich.Lostoepfe.OrderBy(l => l.Reihenfolge).First();
        erster.Teilnehmer.Select(t => t.Name).Should().Contain(team.Name);
    }

    [Fact]
    public async Task VerschiebenInDenselbenTopf_AendertNichts()
    {
        using var umgebung = new ViewModelUmgebung();
        var (turnier, _) = await AuslosungTestaufbau.AnlegenAsync(umgebung);
        var viewModel = umgebung.Erzeugen<AuslosungViewModel>();
        await AuslosungTestaufbau.OeffnenAsync(viewModel, turnier);
        var topf = viewModel.Arbeitsbereich.Lostoepfe[0];
        await viewModel.Arbeitsbereich.InErstenTopfAsync([viewModel.Arbeitsbereich.VerfuegbareTeilnehmer[0]]);
        var vorher = topf.Teilnehmer.Single();

        await viewModel.Arbeitsbereich.TeilnehmerZuTopfVerschiebenAsync([vorher], topf.Id, topf.Id);

        topf.Teilnehmer.Single().EintragId.Should().Be(vorher.EintragId, "der Eintrag wird nicht neu angelegt");
    }

    private static void ErstesTeamZiehen(AuslosungViewModel viewModel) =>
        viewModel.HandZiehung.Toepfe.SelectMany(t => t.Teams).First(t => t.Wahl.IstWaehlbar).Wahl.Waehlen();

    /// <summary>Nimmt die erste wählbare Fläche des Schritts: Team, Gruppe oder Platz.</summary>
    internal static void ZuEndeZiehen(AuslosungViewModel viewModel)
    {
        for (int zug = 0; zug < 200 && !viewModel.HandZiehung.IstFertig; zug++) NaechstenZugZiehen(viewModel);
    }

    private static void NaechstenZugZiehen(AuslosungViewModel viewModel) =>
        viewModel.HandZiehung.Toepfe.SelectMany(t => t.Teams).Select(t => t.Wahl)
            .Concat(viewModel.HandZiehung.Gruppen.Select(g => g.Wahl))
            .Concat(viewModel.HandZiehung.Gruppen.SelectMany(g => g.Plaetze).Select(p => p.Wahl))
            .First(w => w.IstWaehlbar).Waehlen();

    private static IEnumerable<string?> RibbonKennungen(AuslosungViewModel viewModel) =>
        viewModel.RibbonZusatzGruppen.SelectMany(g => g.Aktionen).Select(a => a.AutomationId);

    private sealed class FehlerProtokoll : ILogger<AuslosungViewModel>
    {
        public List<Exception?> Fehler { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Error) Fehler.Add(exception);
        }
    }
}
