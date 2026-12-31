using FluentAssertions;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using static Fussballturnierverwaltung.Tests.Praesentation.ViewModelTestdaten;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#816, K9: Was der Turnierkopf speichert, gilt ohne Neuwahl im Reiter „Runden“. Ohne ListView, die beim
/// Neuladen die Auswahl leert, liefert EF dieselbe Instanz – die Reiter müssen trotzdem neu laden.</summary>
public class TurnierlisteViewModelTests
{
    [Fact]
    public async Task StatuswechselImKopf_SperrtDieRunden_OhneNeuwahl()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, ctx => Turnier(ctx, RegelwerkMitVerfahren(ctx, "Standard")));
        var runden = turnierliste.RundenVm;
        runden.NeueRundeCommand.CanExecute(null).Should().BeTrue("davor: geplant");
        var kopf = turnierliste.TurnierkopfVm;

        kopf.Status.Auswahl = kopf.Status.Optionen.Single(o => o.Wert == TurnierStatus.Auslosung);
        runden.RundenBearbeitbar.Should().BeTrue("#859: die Wahl gilt erst mit „Speichern“");
        await kopf.SpeichernCommand.ExecuteAsync(null);
        await HintergrundAbwartenAsync(turnierliste);

        runden.RundenBearbeitbar.Should().BeFalse();
        runden.NeueRundeCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task GespeichertesStandardRegelwerk_GiltFuerDieKoPruefung_OhneNeuwahl()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, ctx =>
        {
            RegelwerkMitVerfahren(ctx, "Mit Verfahren");
            var turnier = Turnier(ctx);
            turnier.Runden.Add(new TurnierRunde
            {
                Name = "Halbfinale", Reihenfolge = 1, Rundenart = Rundenart.KoRunde,
                EingangsMannschaftsanzahl = 4, AusgangsMannschaftsanzahl = 2
            });
        });
        var runden = turnierliste.RundenVm;
        runden.RundenFehler.Should().ContainSingle(f => f.Text.Contains("benötigt ein Regelwerk", StringComparison.Ordinal),
            "davor: kein Standard");
        var kopf = turnierliste.TurnierkopfVm;

        kopf.StandardRegelwerk = kopf.StandardRegelwerkOptionen.Single(o => o.Anzeige == "Mit Verfahren");
        await kopf.SpeichernCommand.ExecuteAsync(null);
        kopf.Fehlermeldung.Should().BeNull();
        await HintergrundAbwartenAsync(turnierliste);

        runden.RundenFehler.Should().BeEmpty();
    }

    // ── Ungespeicherte Änderungen (#820) ──────────────────────────────────────

    private const int REITER_KOPF = 0;
    private const int REITER_RUNDEN = 1;

    private const string NEUE_RUNDE = "Neue Gruppenphase";
    private const string ANDERES = "Anderes Turnier";
    private const string DRITTES = "Drittes Turnier";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task KopfSpeichern_BehaeltUngespeicherteRunde(bool listeLeertAuswahl)
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);
        var (kopf, runden) = (turnierliste.TurnierkopfVm, turnierliste.RundenVm);
        if (listeLeertAuswahl) WieListView(turnierliste.TabKoordinator);
        turnierliste.TabKoordinator.AktiverTabIndex = REITER_KOPF;

        kopf.Variante = "geändert";
        await kopf.SpeichernCommand.ExecuteAsync(null);
        await HintergrundAbwartenAsync(turnierliste);

        umgebung.Dialog.Rueckfragen.Should().Be(0);
        kopf.HatUngespeicherteAenderungen.Should().BeFalse();
        turnierliste.TabKoordinator.AusgewaehlteInstanz!.Variante.Should().Be("geändert");
        runden.Runden.Should().ContainSingle(r => r.Name == NEUE_RUNDE);
        runden.HatUngespeicherteAenderungen.Should().BeTrue();

        await runden.SpeichernCommand.ExecuteAsync(null);
        GespeicherteRunden(umgebung).Should().Equal(NEUE_RUNDE);
    }

    [Fact]
    public async Task KopfSpeichern_StandardRegelwerkErreichtDieUngespeicherteKoRunde()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, ctx => { RegelwerkMitVerfahren(ctx, "Mit Verfahren"); Turnier(ctx); });
        var (kopf, runden) = (turnierliste.TurnierkopfVm, turnierliste.RundenVm);
        RundeAnlegen(runden, "Finale", Rundenart.KoRunde, 2, 1);
        runden.RundenFehler.Should().Contain(f => f.Text.Contains("benötigt ein Regelwerk", StringComparison.Ordinal));

        kopf.StandardRegelwerk = kopf.StandardRegelwerkOptionen.Single(o => o.Anzeige == "Mit Verfahren");
        await kopf.SpeichernCommand.ExecuteAsync(null);
        await HintergrundAbwartenAsync(turnierliste);

        runden.RundenFehler.Should().BeEmpty();
        runden.SpeichernCommand.CanExecute(null).Should().BeTrue();
    }

    /// <summary>#859: Die neue K.-o.-Runde braucht das neue Standard-Regelwerk, der neue Status sperrte sie.</summary>
    [Fact]
    public async Task StatusSpeichern_MitNeuemRegelwerkUndOffenerKoRunde_SpeichertAlles()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, ctx => { RegelwerkMitVerfahren(ctx, "Mit Verfahren"); Turnier(ctx); });
        var (kopf, runden) = (turnierliste.TurnierkopfVm, turnierliste.RundenVm);
        RundeAnlegen(runden, "Finale", Rundenart.KoRunde, 2, 1);
        kopf.StandardRegelwerk = kopf.StandardRegelwerkOptionen.Single(o => o.Anzeige == "Mit Verfahren");
        kopf.Status.Auswahl = kopf.Status.Optionen.Single(o => o.Wert == TurnierStatus.Auslosung);
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;

        await kopf.SpeichernCommand.ExecuteAsync(null);
        await HintergrundAbwartenAsync(turnierliste);

        kopf.Fehlermeldung.Should().BeNull();
        GespeicherteRunden(umgebung).Should().Equal("Finale");
        GespeicherterStatus(umgebung).Should().Be(TurnierStatus.Auslosung);
        kopf.HatUngespeicherteAenderungen.Should().BeFalse();
    }

    [Theory]
    [InlineData(UngespeichertAntwort.Abbrechen, false, 0)]
    [InlineData(UngespeichertAntwort.Verwerfen, true, 0)]
    [InlineData(UngespeichertAntwort.Speichern, true, 1)]
    public async Task SeiteVerlassenVomKopfAus_FragtNachDerRunde(UngespeichertAntwort antwort, bool darfWeg, int gespeichert)
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);
        turnierliste.TabKoordinator.AktiverTabIndex = REITER_KOPF;
        turnierliste.HatUngespeicherteAenderungen.Should().BeTrue("die Seite meldet auch den nicht offenen Reiter");
        umgebung.Dialog.UngespeichertAntwort = antwort;

        (await turnierliste.VerlassenBestaetigenAsync()).Should().Be(darfWeg);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        umgebung.Dialog.LetzterBereich.Should().Be("im Reiter „Runden“");
        turnierliste.HatUngespeicherteAenderungen.Should().Be(!darfWeg);
        GespeicherteRunden(umgebung).Should().HaveCount(gespeichert);
    }

    [Theory]
    [InlineData(UngespeichertAntwort.Abbrechen, TURNIERNAME, 0)]
    [InlineData(UngespeichertAntwort.Verwerfen, ANDERES, 0)]
    [InlineData(UngespeichertAntwort.Speichern, ANDERES, 1)]
    public async Task Turnierwechsel_FragtNachKopfUndRunden(UngespeichertAntwort antwort, string danach, int gespeichert)
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);
        turnierliste.TurnierkopfVm.Variante = "geändert";
        umgebung.Dialog.UngespeichertAntwort = antwort;
        var meldungen = 0;
        turnierliste.TabKoordinator.AusgewaehlteInstanzGesetzt += _ => meldungen++;

        await WaehlenAsync(turnierliste, ANDERES);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        umgebung.Dialog.LetzterBereich.Should().Be("in den Reitern „Turnierkopf“ und „Runden“");
        turnierliste.TabKoordinator.AusgewaehlteInstanz!.Name.Should().Be(danach);
        turnierliste.TurnierkopfVm.Name.Should().Be(danach);
        turnierliste.RundenVm.AktuelleInstanz!.Name.Should().Be(danach);
        umgebung.Erzeugen<AusgewaehlteTurnierInstanzService>().TurnierInstanzId
            .Should().Be(turnierliste.TabKoordinator.AusgewaehlteInstanz.Id);
        var abgebrochen = antwort == UngespeichertAntwort.Abbrechen;
        turnierliste.HatUngespeicherteAenderungen.Should().Be(abgebrochen);
        meldungen.Should().Be(abgebrochen ? 0 : 1, "#336: je Wechsel ein Neuladen");
        GespeicherteRunden(umgebung).Should().HaveCount(gespeichert);
        GespeicherteVariante(umgebung).Should().Be(gespeichert == 1 ? "geändert" : "");
    }

    [Fact]
    public async Task ZweiterWechsel_WaehrendDerRueckfrage_VerwirftNichts()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);
        var rueckfrage = umgebung.Dialog.OffeneRueckfrage = new TaskCompletionSource<UngespeichertAntwort>();

        await WaehlenAsync(turnierliste, ANDERES);
        await WaehlenAsync(turnierliste, DRITTES);

        turnierliste.TabKoordinator.AusgewaehlteInstanz!.Name.Should().Be(ANDERES, "der erste Wechsel ist noch offen");
        turnierliste.RundenVm.Runden.Should().ContainSingle(r => r.Name == NEUE_RUNDE);

        rueckfrage.SetResult(UngespeichertAntwort.Speichern);
        await HintergrundAbwartenAsync(turnierliste);
        umgebung.Dialog.Rueckfragen.Should().Be(1);
        turnierliste.RundenVm.AktuelleInstanz!.Name.Should().Be(ANDERES);
        GespeicherteRunden(umgebung).Should().Equal(NEUE_RUNDE);
    }

    /// <summary>#860: Die Liste nimmt vor dem Dialog noch eine zweite Wahl an.</summary>
    [Theory]
    [InlineData(UngespeichertAntwort.Abbrechen, TURNIERNAME)]
    [InlineData(UngespeichertAntwort.Verwerfen, ANDERES)]
    [InlineData(UngespeichertAntwort.Speichern, ANDERES)]
    public async Task ZurueckGewaehlt_WaehrendDerRueckfrage_ListeUndReiterStimmenUeberein(
        UngespeichertAntwort antwort, string danach)
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);
        var rueckfrage = umgebung.Dialog.OffeneRueckfrage = new TaskCompletionSource<UngespeichertAntwort>();
        var meldungen = 0;
        turnierliste.TabKoordinator.AusgewaehlteInstanzGesetzt += _ => meldungen++;

        await WaehlenAsync(turnierliste, ANDERES);
        await WaehlenAsync(turnierliste, TURNIERNAME);
        rueckfrage.SetResult(antwort);
        await HintergrundAbwartenAsync(turnierliste);

        turnierliste.TabKoordinator.AusgewaehlteInstanz!.Name.Should().Be(danach);
        turnierliste.RundenVm.AktuelleInstanz!.Name.Should().Be(danach);
        umgebung.Erzeugen<AusgewaehlteTurnierInstanzService>().TurnierInstanzId
            .Should().Be(turnierliste.TabKoordinator.AusgewaehlteInstanz.Id);
        meldungen.Should().Be(antwort == UngespeichertAntwort.Abbrechen ? 0 : 1, "#336: je Wechsel ein Neuladen");
    }

    /// <summary>#868: Die Suche hat die Markierung geleert, „Abbrechen“ stellt sie her – sofern die Liste das Turnier zeigt.</summary>
    [Theory]
    [InlineData(null, TURNIERNAME)]
    [InlineData(ANDERES, null)]
    public async Task Abbrechen_NachGeleerterAuswahl_MarkiertDasGezeigteTurnier(string? suche, string? markiert)
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Abbrechen;
        turnierliste.TabKoordinator.Suchbegriff = suche;
        turnierliste.TabKoordinator.AusgewaehlteInstanz = null;

        await WaehlenAsync(turnierliste, ANDERES);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        (turnierliste.TabKoordinator.AusgewaehlteInstanz?.Name).Should().Be(markiert);
        turnierliste.RundenVm.AktuelleInstanz!.Name.Should().Be(TURNIERNAME);
        turnierliste.RundenVm.HatUngespeicherteAenderungen.Should().BeTrue();
    }

    [Fact]
    public async Task AusgeblendetesTurnier_BehaeltDasNeueTurnierImKopf()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, MehrereTurniere);
        turnierliste.TurnierkopfVm.NeuCommand.Execute(null);
        turnierliste.TurnierkopfVm.Name = "Neues Turnier";

        turnierliste.TabKoordinator.AusgewaehlteInstanz = null;
        await WaehlenAsync(turnierliste, TURNIERNAME);

        turnierliste.TurnierkopfVm.Name.Should().Be("Neues Turnier");
    }

    [Fact]
    public async Task Turnierwechsel_SpeichernScheitert_BleibtUndZeigtDieRunden()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);
        turnierliste.RundenVm.Formular.Name = "";
        turnierliste.RundenVm.HatRundenFehler.Should().BeTrue();
        turnierliste.TurnierkopfVm.Variante = "geändert";
        turnierliste.TabKoordinator.AktiverTabIndex = REITER_KOPF;
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;

        await WaehlenAsync(turnierliste, ANDERES);

        turnierliste.TabKoordinator.AusgewaehlteInstanz!.Name.Should().Be(TURNIERNAME);
        turnierliste.TabKoordinator.AktiverTabIndex.Should().Be(REITER_RUNDEN);
        turnierliste.RundenVm.Runden.Should().ContainSingle();
        turnierliste.RundenVm.HatUngespeicherteAenderungen.Should().BeTrue();
        GespeicherteVariante(umgebung).Should().Be("geändert", "der Kopf ließ sich speichern");
    }

    /// <summary>#859 K12: Der neue Status sperrt die Runden, deshalb erst sie klären.</summary>
    [Theory]
    [InlineData(UngespeichertAntwort.Abbrechen, TurnierStatus.Geplant, 0, "")]
    [InlineData(UngespeichertAntwort.Verwerfen, TurnierStatus.Auslosung, 0, "geändert")]
    [InlineData(UngespeichertAntwort.Speichern, TurnierStatus.Auslosung, 1, "geändert")]
    public async Task StatusSpeichern_FragtVorherNachDerRunde(
        UngespeichertAntwort antwort, TurnierStatus danach, int gespeichert, string variante)
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);
        var kopf = turnierliste.TurnierkopfVm;
        kopf.Variante = "geändert";
        kopf.Status.Auswahl = kopf.Status.Optionen.Single(o => o.Wert == TurnierStatus.Auslosung);
        umgebung.Dialog.Rueckfragen.Should().Be(0, "die Wahl allein fragt nicht");
        umgebung.Dialog.UngespeichertAntwort = antwort;

        await kopf.SpeichernCommand.ExecuteAsync(null);
        await HintergrundAbwartenAsync(turnierliste);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        umgebung.Dialog.LetzterBereich.Should().Be("im Reiter „Runden“");
        kopf.Fehlermeldung.Should().BeNull();
        turnierliste.RundenVm.AktuelleInstanz!.Status.Should().Be(danach);
        kopf.HatUngespeicherteAenderungen.Should().Be(antwort == UngespeichertAntwort.Abbrechen);
        GespeicherteRunden(umgebung).Should().HaveCount(gespeichert);
        GespeicherteVariante(umgebung).Should().Be(variante);
    }

    /// <summary>#859 K11, K13: Die Wahl ändert noch nichts; beim Speichern gilt die Regelwerk-Pflicht.</summary>
    [Fact]
    public async Task Statuswahl_ErstMitSpeichern_UndNurMitRegelwerk()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, ctx =>
        {
            var turnier = Turnier(ctx);
            turnier.Runden.Add(new TurnierRunde
            {
                Name = "Gruppenphase", Reihenfolge = 1, Rundenart = Rundenart.Gruppenphase,
                EingangsMannschaftsanzahl = 8, AusgangsMannschaftsanzahl = 4
            });
        });
        var kopf = turnierliste.TurnierkopfVm;
        kopf.Status.Auswahl = kopf.Status.Optionen.Single(o => o.Wert == TurnierStatus.Auslosung);

        GespeicherterStatus(umgebung).Should().Be(TurnierStatus.Geplant);
        kopf.SpeichernCommand.CanExecute(null).Should().BeTrue();
        await kopf.SpeichernCommand.ExecuteAsync(null);
        await HintergrundAbwartenAsync(turnierliste);

        kopf.Fehlermeldung.Should().Contain("Regelwerk");
        GespeicherterStatus(umgebung).Should().Be(TurnierStatus.Geplant);

        await kopf.AbbrechenCommand.ExecuteAsync(null);
        kopf.Status.Wert.Should().Be(TurnierStatus.Geplant);
        kopf.HatUngespeicherteAenderungen.Should().BeFalse();
    }

    private static TurnierStatus GespeicherterStatus(ViewModelUmgebung umgebung)
    {
        var status = TurnierStatus.Geplant;
        umgebung.Vorbereiten(ctx => status = ctx.TurnierInstanzen.First().Status);
        return status;
    }

    /// <summary>#859 K9, K10.</summary>
    [Theory]
    [InlineData(UngespeichertAntwort.Speichern, 1)]
    [InlineData(UngespeichertAntwort.Verwerfen, 0)]
    public async Task OffenesTurnierteam_UeberlebtKopfSpeichern_UndBeimTurnierwechselWirdGefragt(
        UngespeichertAntwort antwort, int gespeichert)
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, ctx => { MehrereTurniere(ctx); ctx.Add(new Benutzerkonto { Name = "Anna" }); });
        var (kopf, team) = (turnierliste.TurnierkopfVm, turnierliste.TeamVm);
        team.Liste.Kandidaten.Single().IstAngehakt = true;
        team.Liste.HinzufuegenCommand.Execute(null);

        kopf.Variante = "geändert";
        await kopf.SpeichernCommand.ExecuteAsync(null);
        await HintergrundAbwartenAsync(turnierliste);
        team.HatUngespeicherteAenderungen.Should().BeTrue("der Turnierkopf speichert nur sich");
        turnierliste.HatUngespeicherteAenderungen.Should().BeTrue();

        umgebung.Dialog.UngespeichertAntwort = antwort;
        await WaehlenAsync(turnierliste, ANDERES);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        umgebung.Dialog.LetzterBereich.Should().Be("im Reiter „Turnierteam“");
        turnierliste.HatUngespeicherteAenderungen.Should().BeFalse();
        var zuordnungen = 0;
        umgebung.Vorbereiten(ctx => zuordnungen = ctx.Turnierzuordnungen.Count());
        zuordnungen.Should().Be(gespeichert);
    }

    /// <summary>#859 K12: Eine Vorlage hat kein Turnierteam, deshalb wird es vorher gespeichert.</summary>
    [Fact]
    public async Task StatusVorlageSpeichern_SpeichertVorherDasTurnierteam()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, ctx => { MehrereTurniere(ctx); ctx.Add(new Benutzerkonto { Name = "Anna" }); });
        var (kopf, team) = (turnierliste.TurnierkopfVm, turnierliste.TeamVm);
        team.Liste.Kandidaten.Single().IstAngehakt = true;
        team.Liste.HinzufuegenCommand.Execute(null);
        kopf.Status.Auswahl = kopf.Status.Optionen.Single(o => o.Wert == TurnierStatus.Vorlage);
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;

        await kopf.SpeichernCommand.ExecuteAsync(null);
        await HintergrundAbwartenAsync(turnierliste);

        umgebung.Dialog.LetzterBereich.Should().Be("im Reiter „Turnierteam“");
        kopf.Fehlermeldung.Should().BeNull();
        team.Hinweis.Should().Be(TurnierteamViewModel.VORLAGE_HINWEIS);
        var zuordnungen = 0;
        umgebung.Vorbereiten(ctx => zuordnungen = ctx.Turnierzuordnungen.Count());
        zuordnungen.Should().Be(1);
    }

    [Fact]
    public async Task AusVorlage_Abgebrochen_BehaeltDieRunde()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);

        await turnierliste.TurnierkopfVm.AusVorlageErstellenCommand.ExecuteAsync(null);
        await HintergrundAbwartenAsync(turnierliste);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        turnierliste.RundenVm.HatUngespeicherteAenderungen.Should().BeTrue();
    }

    [Fact]
    public async Task AusgeblendetesTurnier_BehaeltDieRunde_DerNaechsteWechselFragt()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);
        var koordinator = turnierliste.TabKoordinator;

        koordinator.AusgewaehlteInstanz = null; // wie die ListView, wenn die Suche das Turnier ausblendet
        await HintergrundAbwartenAsync(turnierliste);
        turnierliste.RundenVm.HatUngespeicherteAenderungen.Should().BeTrue();
        turnierliste.RundenTabAktiv.Should().BeTrue();

        await WaehlenAsync(turnierliste, TURNIERNAME);
        umgebung.Dialog.Rueckfragen.Should().Be(0, "dasselbe Turnier");
        turnierliste.RundenVm.Runden.Should().ContainSingle(r => r.Name == NEUE_RUNDE);

        koordinator.AusgewaehlteInstanz = null;
        await WaehlenAsync(turnierliste, ANDERES);
        umgebung.Dialog.Rueckfragen.Should().Be(1);
        turnierliste.RundenVm.Runden.Should().ContainSingle(r => r.Name == NEUE_RUNDE, "abgebrochen");
    }

    [Theory]
    [InlineData(UngespeichertAntwort.Abbrechen, true, 0)]
    [InlineData(UngespeichertAntwort.Speichern, false, 1)]
    public async Task NeuesTurnierSpeichern_FragtNachDerRundeDesAlten(UngespeichertAntwort antwort, bool nochNeu, int gespeichert)
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);
        var kopf = turnierliste.TurnierkopfVm;
        umgebung.Dialog.UngespeichertAntwort = antwort;
        kopf.NeuCommand.Execute(null);
        (kopf.Name, kopf.SaisonOderJahr) = ("Neues Turnier", "2028");

        await kopf.SpeichernCommand.ExecuteAsync(null);
        await HintergrundAbwartenAsync(turnierliste);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        umgebung.Dialog.LetzterBereich.Should().Be("im Reiter „Runden“");
        kopf.Name.Should().Be("Neues Turnier");
        kopf.IstNeuModus.Should().Be(nochNeu);
        turnierliste.RundenVm.AktuelleInstanz!.Name.Should().Be(nochNeu ? TURNIERNAME : "Neues Turnier");
        GespeicherteRunden(umgebung).Should().HaveCount(gespeichert);
    }

    [Theory]
    [InlineData(UngespeichertAntwort.Abbrechen, false, "geändert")]
    [InlineData(UngespeichertAntwort.Verwerfen, true, "")]
    public async Task Neu_FragtBeiOffenemKopf(UngespeichertAntwort antwort, bool neu, string variante)
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, MehrereTurniere);
        await WaehlenAsync(turnierliste, TURNIERNAME);
        var kopf = turnierliste.TurnierkopfVm;
        kopf.Variante = "geändert";
        umgebung.Dialog.UngespeichertAntwort = antwort;

        await kopf.NeuCommand.ExecuteAsync(null);
        await HintergrundAbwartenAsync(turnierliste);

        umgebung.Dialog.Rueckfragen.Should().Be(1);
        kopf.IstNeuModus.Should().Be(neu);
        kopf.Variante.Should().Be(variante);
    }

    [Fact]
    public async Task SeiteVerlassen_NeuesTurnierGespeichert_RundenScheitern_BleibtBeimTurnierDerRunden()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await MitUngespeicherterRundeAsync(umgebung);
        turnierliste.RundenVm.Formular.Name = "";
        var kopf = turnierliste.TurnierkopfVm;
        kopf.NeuCommand.Execute(null);
        (kopf.Name, kopf.SaisonOderJahr) = ("Neues Turnier", "2028");
        umgebung.Dialog.UngespeichertAntwort = UngespeichertAntwort.Speichern;

        (await turnierliste.VerlassenBestaetigenAsync()).Should().BeFalse();
        await HintergrundAbwartenAsync(turnierliste);

        turnierliste.TabKoordinator.Instanzen.Should().Contain(i => i.Name == "Neues Turnier", "der Kopf ließ sich speichern");
        turnierliste.TabKoordinator.AusgewaehlteInstanz!.Name.Should().Be(TURNIERNAME);
        turnierliste.RundenVm.Runden.Should().ContainSingle();
        turnierliste.RundenVm.HatUngespeicherteAenderungen.Should().BeTrue();
    }

    [Fact]
    public async Task OhneAenderungen_KeineRueckfrage()
    {
        using var umgebung = new ViewModelUmgebung();
        var turnierliste = await OeffnenAsync(umgebung, MehrereTurniere);

        await WaehlenAsync(turnierliste, ANDERES);
        (await turnierliste.VerlassenBestaetigenAsync()).Should().BeTrue();

        umgebung.Dialog.Rueckfragen.Should().Be(0);
        turnierliste.TurnierkopfVm.Name.Should().Be(ANDERES);
    }

    private static void MehrereTurniere(TurnierverwaltungDbContext ctx)
    {
        var regelwerk = RegelwerkMitVerfahren(ctx, "Standard");
        Turnier(ctx, regelwerk);
        Turnier(ctx, regelwerk, ANDERES);
        Turnier(ctx, regelwerk, DRITTES);
    }

    private static async Task<TurnierlisteViewModel> MitUngespeicherterRundeAsync(ViewModelUmgebung umgebung)
    {
        var turnierliste = await OeffnenAsync(umgebung, MehrereTurniere);
        turnierliste.TabKoordinator.AktiverTabIndex = REITER_RUNDEN;
        RundeAnlegen(turnierliste.RundenVm, NEUE_RUNDE, Rundenart.Gruppenphase, 8, 4, 2);
        turnierliste.RundenVm.HatRundenFehler.Should().BeFalse("davor: speicherbar");
        return turnierliste;
    }

    private static async Task WaehlenAsync(TurnierlisteViewModel turnierliste, string name)
    {
        var koordinator = turnierliste.TabKoordinator;
        koordinator.AusgewaehlteInstanz = koordinator.Instanzen.Single(i => i.Name == name);
        await HintergrundAbwartenAsync(turnierliste);
    }

    // Die ListView der WinUI leert die Auswahl, sobald ihr Eintrag aus der Liste verschwindet.
    private static void WieListView(TurnierTabKoordinator koordinator) =>
        koordinator.Instanzen.CollectionChanged += (_, _) =>
        {
            if (koordinator.Instanzen.Count == 0) koordinator.AusgewaehlteInstanz = null;
        };

    private static List<string> GespeicherteRunden(ViewModelUmgebung umgebung)
    {
        List<string> namen = [];
        umgebung.Vorbereiten(ctx => namen = [.. ctx.TurnierRunden.Select(r => r.Name)]);
        return namen;
    }

    private static string GespeicherteVariante(ViewModelUmgebung umgebung)
    {
        var variante = "";
        umgebung.Vorbereiten(ctx => variante = ctx.TurnierInstanzen.Single(i => i.Name == TURNIERNAME).Variante);
        return variante;
    }

    // ── Bausteine ─────────────────────────────────────────────────────────────

    internal static async Task<TurnierlisteViewModel> OeffnenAsync(
        ViewModelUmgebung umgebung, Action<TurnierverwaltungDbContext> anlegen)
    {
        umgebung.Vorbereiten(anlegen);
        umgebung.Erzeugen<AusgewaehlteTurnierInstanzService>().TurnierInstanzId =
            umgebung.Kontext.TurnierInstanzen.Single(i => i.Name == TURNIERNAME).Id;
        var turnierliste = umgebung.Erzeugen<TurnierlisteViewModel>();
        await turnierliste.AktivierenAsync();
        return turnierliste;
    }

    // Wechsel, Neuladen der Liste und der Reiter reihen sich nacheinander hinter denselben Schutz ein.
    internal static async Task HintergrundAbwartenAsync(TurnierlisteViewModel turnierliste)
    {
        for (var durchlauf = 0; durchlauf < 5; durchlauf++)
            await turnierliste.TabKoordinator.SequenziellMitDbContextSchutzAsync(() => Task.CompletedTask);
    }
}
