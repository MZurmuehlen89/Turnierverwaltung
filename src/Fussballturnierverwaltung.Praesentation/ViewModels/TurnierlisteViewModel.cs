using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Microsoft.Extensions.Logging;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>
/// "Turniere"-Seite (Issue #297) — die EINE vereinheitlichte Turnier-View, Composite aus Turnierkopf-,
/// Runden- (inkl. Übergangsregeln, #348), Vorbelegungs- und Turnierteam-Tab (#847) unter einer geteilten Instanzliste (Status-Filter
/// Turniere/Vorlagen). Ersetzt sowohl die bisherige "Turniervorlagen"-Seite (#284) als auch die Platzhalter
/// "Turnierkopf"/"Turnierdefinition" — eine Vorlage ist seit #294 einfach eine <c>TurnierInstanz</c> mit
/// Status <c>Vorlage</c>, die je nach Status unterschiedliche Interaktionen freischaltet, statt zwei
/// parallele View-Bäume zu pflegen.
/// </summary>
public class TurnierlisteViewModel : ViewModelBase, IRibbonAware, IHatUngespeicherteAenderungen, IVerlassenBestaetigen, IHatBereichsbild, IVerlierbareEingaben
{
    private readonly ILogger<TurnierlisteViewModel> _logger;
    private readonly TurnierInstanzService _service;
    private readonly UngespeicherteReiter _ungespeichert;

    public TurnierkopfViewModel TurnierkopfVm { get; }
    public RundenViewModel RundenVm { get; }
    public VorbelegungViewModel VorbelegungVm { get; }
    public TurnierteamViewModel TeamVm { get; }

    public TurnierTabKoordinator TabKoordinator { get; }

    /// <summary>Stammdaten und Turnierliste werden noch geladen (die Web-Seite zeichnet schon davor, #799).</summary>
    public bool IstLadend { get; private set => SetProperty(ref field, value); } = true;

    /// <summary>Runden/Übergänge/Vorbelegung dürfen erst bearbeitet werden, sobald ein Turnier gewählt UND
    /// gespeichert ist (eine neu angelegte, noch nicht gespeicherte Instanz hat keine Id, Runden können ihr
    /// noch nicht zugeordnet werden). Das feinere Status-Gating (Geplant/Vorlage vs. Auslosung/Laufend/…)
    /// sitzt auf Formular-Ebene in <see cref="RundenViewModel.RundenBearbeitbar"/>.</summary>
    public bool RundenTabAktiv => TabKoordinator.AusgewaehlteInstanz is not null || _ungespeichert.TurnierHalten;

    /// <summary>Vorlagen haben kein Turnierteam (#847).</summary>
    public bool TeamTabAktiv => RundenTabAktiv && TabKoordinator.AusgewaehlteInstanz?.Status != TurnierStatus.Vorlage;

#pragma warning disable S107 // setzt die vier Reiter unter einer gemeinsamen Turnierliste zusammen (#513)
    public TurnierlisteViewModel(
        TurnierInstanzService service,
        TurnierkopfViewModel turnierkopfVm,
        RundenViewModel rundenVm,
        VorbelegungViewModel vorbelegungVm,
        TurnierteamViewModel teamVm,
        AusgewaehlteTurnierInstanzService turnierAuswahlService,
        TurnierGruppenzustand gruppenzustand,
        IDialogService dialogService,
        ILogger<TurnierlisteViewModel> logger)
#pragma warning restore S107
    {
        _logger = logger;
        _service = service;
        TurnierkopfVm = turnierkopfVm;
        RundenVm = rundenVm;
        VorbelegungVm = vorbelegungVm;
        TeamVm = teamVm;

        // Geteilter Kontext-Service (#299) — hält die Auswahl über den Wechsel zu "Turnierdurchführung"
        // hinweg, da beide ViewModels per Transient-Scope bei jeder Navigation neu erzeugt werden.
        TabKoordinator = new TurnierTabKoordinator(service, [TurnierkopfVm, RundenVm, VorbelegungVm, TeamVm], turnierAuswahlService, vorlagenUmschaltbar: true, gruppenzustand: gruppenzustand);
        _ungespeichert = new UngespeicherteReiter(TurnierkopfVm, RundenVm, TeamVm, VorbelegungVm, dialogService,
            reiter => TabKoordinator.AktiverTabIndex = Array.IndexOf(TabKoordinator.Tabs, reiter));

        ReiterVerbinden();
        NeuLadenNachAenderungenVerbinden();
        TurnierkopfVm.Konflikt.Einrichten(FremdenStandLadenAsync);
        RundenVm.Konflikt.Einrichten(FremdenStandLadenAsync);
        VorbelegungVm.Konflikt.Einrichten(FremdenStandLadenAsync);
    }

    /// <summary>Gemeinsamer Schutz, Auswahl und Rückfragen der Reiter; nur einmal, aus dem Konstruktor.</summary>
    private void ReiterVerbinden()
    {
        // Aktionen aller Reiter reihen sich hinter einen Turnierwechsel ein und umgekehrt (#416, analog #413/#415).
        TurnierkopfVm.DbContextSchutz = TabKoordinator.DbContextSchutz;
        RundenVm.DbContextSchutz = TabKoordinator.DbContextSchutz;
        VorbelegungVm.DbContextSchutz = TabKoordinator.DbContextSchutz;
        TeamVm.Liste.DbContextSchutz = TabKoordinator.DbContextSchutz;

        VorbelegungVm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(VorbelegungViewModel.IstBegonnen))
                OnPropertyChanged(nameof(HatVerlierbareEingaben));
        };

        TabKoordinator.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TurnierTabKoordinator.AusgewaehlteInstanz))
            {
                OnPropertyChanged(nameof(RundenTabAktiv));
                OnPropertyChanged(nameof(TeamTabAktiv));
            }
            // "Neu" legt an, was die Liste gerade zeigt (#382).
            if (e.PropertyName == nameof(TurnierTabKoordinator.NurVorlagenAnzeigen))
                TurnierkopfVm.StatusFuerNeueInstanz = TabKoordinator.NurVorlagenAnzeigen ? TurnierStatus.Vorlage : TurnierStatus.Geplant;
        };

        // Die ausgewählte Instanz wird direkt an alle Kind-ViewModels durchgereicht, NACHEINANDER (nicht per
        // Fire-and-Forget parallel) — die Kind-ViewModels teilen sich denselben Scoped-DbContext über
        // ihre Services, ein gleichzeitiger Start mehrerer DB-Abfragen auf derselben Kontext-Instanz wirft
        // "A second operation was started on this context instance before a previous operation completed"
        // (Fund aus #297-Test, siehe auch feedback_dbcontext_concurrency in Memory). Zusätzlich überlappen
        // sich bei schnellem Durchsteppen der Instanzliste (z.B. Pfeiltasten) auch ZWEI dieser Fire-and-
        // Forget-Aufrufe selbst, mit demselben Symptom — TabKoordinator.SequenziellMitDbContextSchutzAsync
        // serialisiert das (#189-Nebenfund, gemeinsame Basis mit TurnierdurchfuehrungViewModel, siehe #317).
        TabKoordinator.AusgewaehlteInstanzGesetzt += instanz => _ = InstanzAnKindViewModelsWeiterreichenAsync(instanz, "Turnierwechsel");

        TabKoordinator.AktivesTabZustandGeaendert += (_, _) => RibbonEigenschaftenGeaendertMelden();

        // Änderungen in Kopf und Runden und eine begonnene Vorbelegung überleben den Reiterwechsel (kein Reload), nicht
        // aber Turnierwechsel und "Aus Vorlage erstellen" — davor nachfragen (#820). Speichern lässt die
        // Änderungen des anderen Reiters stehen und verwirft nur die Vorbelegung.
        TabKoordinator.BeiLeererAuswahlHalten = () => _ungespeichert.TurnierHalten;
        TabKoordinator.InstanzVerlassenBestaetigen = TurnierwechselKlaerenAsync;
        TurnierkopfVm.VorAenderungBestaetigen = KlaerenUndListeNachziehenAsync;
        TurnierkopfVm.VorSpeichernBestaetigen = _ungespeichert.VorKopfSpeichernKlaerenAsync;
        RundenVm.VorAenderungBestaetigen = _ungespeichert.VorbelegungKlaerenAsync;
    }

    // ── Ungespeicherte Änderungen (#820) ──────────────────────────────────────

    // Die Liste lädt der Koordinator selbst neu: Er weiß, welches Turnier danach gewählt ist.
    private async Task<bool> TurnierwechselKlaerenAsync()
    {
        if (_ungespeichert.KlaerungLaeuft) return false;
        bool geklaert = await _ungespeichert.KlaerenAsync();
        if (_ungespeichert.ImKopfGespeichert is not null) TabKoordinator.ListeNachWechselNeuLaden = ListeNeuLadenAsync;
        return geklaert;
    }

    private async Task<bool> KlaerenUndListeNachziehenAsync()
    {
        if (_ungespeichert.KlaerungLaeuft) return false;
        bool geklaert = await _ungespeichert.KlaerenAsync();
        // Scheitern danach die Runden, bleibt ihr Turnier gewählt: Der Kopf kann ein neues angelegt haben.
        if (_ungespeichert.ImKopfGespeichert is { } gespeichert)
            await ListeNeuLadenAsync(geklaert ? gespeichert.Id : RundenVm.AktuelleInstanz?.Id);
        // Schon eingereihte Ladevorgänge der Reiter abwarten: Beim Verlassen der Seite endet danach ihr DbContext.
        await TabKoordinator.SequenziellMitDbContextSchutzAsync(() => Task.CompletedTask);
        return geklaert;
    }

    private async Task ListeNeuLadenAsync(int? instanzId)
    {
        // Vor dem Warten auf den Schutz, damit die Sperre lückenlos an die des Speicherns anschließt (#856).
        using var sperre = TurnierkopfVm.EingabeSperren();
        await TabKoordinator.SequenziellMitDbContextSchutzAsync(
            async () =>
            {
                using var vorgang = _logger.Vorgang($"Turniere: Turnierliste neu laden (Instanz {instanzId}, nach Änderung im Turnierkopf)", "Turnierliste wird aktualisiert …");
                await TabKoordinator.InstanzenNeuLadenAsync(instanzId);
            },
            ex =>
            {
                _logger.LogError(ex, "Turnierliste neu laden fehlgeschlagen (Instanz {InstanzId}).", instanzId);
                TurnierkopfVm.Fehlermeldung = Fehlertext.BereitsProtokolliert(ex);
            });
    }

    // ── Fremde Änderungen (#656) ──────────────────────────────────────────────

    /// <summary>„Neu laden“ nach einem Konflikt. Kopf und Runden gelten als ein Stand: Offene Änderungen in beiden
    /// beruhen auf dem alten und ließen sich nie mehr speichern, also gehen beide mit.</summary>
    private async Task FremdenStandLadenAsync()
    {
        var vorbelegteRunde = VorbelegungVm.AusgewaehlteRunde?.Runde.Id;
        using var sperre = TurnierkopfVm.EingabeSperren();
        await TabKoordinator.SequenziellMitDbContextSchutzAsync(
            async () =>
            {
                using var vorgang = _logger.Vorgang("Turniere: fremden Stand laden", "Turnier wird geladen …");
                var instanzId = (TabKoordinator.AusgewaehlteInstanz ?? TurnierkopfVm.AktuelleInstanz)?.Id;
                // Vor der Liste, sie zeigt dieselben Objekte
                if (instanzId is { } id) await _service.AuffrischenAsync(id);
                RundenVm.AenderungenAufgeben();
                await TabKoordinator.InstanzenNeuLadenAsync(instanzId);
            },
            ex =>
            {
                _logger.LogError(ex, "Fremden Stand laden fehlgeschlagen.");
                TurnierkopfVm.Fehlermeldung = RundenVm.Fehlermeldung = Fehlertext.BereitsProtokolliert(ex);
            });
        // Die Reiter lädt die Auswahlmeldung, eingereiht hinter die Liste.
        await TabKoordinator.SequenziellMitDbContextSchutzAsync(() => Task.CompletedTask);
        VorbelegungVm.RundeWaehlen(vorbelegteRunde);
    }

    /// <summary>Nicht, solange Rundenänderungen stehen bleiben: Mit dem neuen Stempel überschrieben sie die fremden.</summary>
    private async Task<bool> AuffrischenAsync(TurnierInstanz? instanz) =>
        instanz is null || RundenBleibenStehen(instanz) || await _service.AuffrischenAsync(instanz.Id);

    /// <summary>Offene Rundenänderungen am selben Turnier bleiben beim Neuladen stehen (#820).</summary>
    private bool RundenBleibenStehen(TurnierInstanz instanz) =>
        RundenVm.HatUngespeicherteAenderungen && RundenVm.AktuelleInstanz?.Id == instanz.Id;

    private async Task RundenSetzenAsync(TurnierInstanz? instanz)
    {
        if (instanz is not null && RundenBleibenStehen(instanz))
            RundenVm.KopfstandUebernehmen(instanz);
        else
            await RundenVm.InstanzSetzenAsync(instanz);
    }

    /// <summary>Ebenso das Turnierteam (#859).</summary>
    private async Task TeamSetzenAsync(TurnierInstanz? instanz)
    {
        if (instanz is not null && TeamVm.HatUngespeicherteAenderungen && TeamVm.TurnierId == instanz.Id) return;
        await TeamVm.InstanzSetzenAsync(instanz);
    }

    /// <summary>Was ein Reiter speichert, laden die anderen neu; nur einmal, aus dem Konstruktor.</summary>
    private void NeuLadenNachAenderungenVerbinden()
    {
        TabKoordinator.AktiverTabGewechselt += (_, _) =>
        {
            if (TabKoordinator.AktivesTab == TurnierkopfVm) ProtokollImKopfAktualisieren();
        };

        // Nach Speichern/Löschen im Turnierkopf-Tab die geteilte Instanzliste neu laden und die
        // (ggf. neue) Instanz erneut auswählen — löst über AusgewaehlteInstanzGesetzt automatisch den Reload
        // der übrigen Tabs mit aus. Über denselben TabKoordinator-Lock wie die Weiterreichung selbst (#338)
        // — sonst könnte dieser direkte DB-Zugriff einen parallel laufenden, gesperrten Reload treffen
        // (z.B. Speichern im Turnierkopf während gleichzeitig per Pfeiltaste die Instanz gewechselt wird).
        // Speichert die Rückfrage (#820), lädt erst deren Aufrufer neu – er weiß, welches Turnier danach gewählt ist.
        TurnierkopfVm.InstanzGeaendert += instanz =>
        {
            if (_ungespeichert.KlaerungLaeuft) _ungespeichert.KopfGespeichertMerken(instanz);
            else _ = ListeNeuLadenAsync(instanz?.Id);
        };

        // Nach Speichern im Runden-Tab liest VorbelegungVm (PaarungFestVorgegeben, Rundenstruktur für
        // "RUNDEN MIT FESTER PAARUNG") unabhängig frisch aus der DB — ohne diesen Reload blieb der
        // Vorbelegung-Tab nach dem Setzen von "Paarung fest vorgegeben" leer (Fund aus #297-Test). Ebenfalls
        // über den TabKoordinator-Lock (#338) statt direktem Fire-and-Forget-Zugriff auf denselben Grund.
        RundenVm.RundenGespeichert += instanz => _ = TabKoordinator.SequenziellMitDbContextSchutzAsync(
            async () =>
            {
                using var vorgang = _logger.Vorgang($"Turniere: Vorbelegung neu laden (Instanz {instanz.Id}, nach Speichern der Runden)", "Vorbelegung wird geladen …");
                await VorbelegungVm.InstanzSetzenAsync(instanz);
                await TurnierkopfVm.StandardOptionenNachRundenAktualisierenAsync(instanz.Id); // #709
            },
            ex =>
            {
                _logger.LogError(ex, "Vorbelegung neu laden fehlgeschlagen (Instanz {InstanzId}).", instanz.Id);
                VorbelegungVm.Fehlermeldung = Fehlertext.BereitsProtokolliert(ex);
            });
    }

    private void ProtokollImKopfAktualisieren() => _ = TabKoordinator.SequenziellMitDbContextSchutzAsync(
        TurnierkopfVm.ProtokollAktualisierenAsync,
        ex =>
        {
            _logger.LogError(ex, "Angaben zum Turnier neu laden fehlgeschlagen.");
            TurnierkopfVm.Fehlermeldung = Fehlertext.BereitsProtokolliert(ex);
        });

    private async Task InstanzAnKindViewModelsWeiterreichenAsync(TurnierInstanz? instanz, string ausloeser)
    {
        // Frei schon nach dem Turnierkopf, nicht erst nach den übrigen Reitern (#856).
        using var sperre = TurnierkopfVm.EingabeSperren();
        await TabKoordinator.SequenziellMitDbContextSchutzAsync(
            async () =>
            {
                using var vorgang = _logger.Vorgang($"Turniere: alle Reiter laden (Instanz {instanz?.Id}, {ausloeser})", "Turnier wird geladen …");
                bool vorhanden = await AuffrischenAsync(instanz);
                if (!vorhanden) instanz = null;
                await TurnierkopfVm.InstanzSetzenAsync(instanz);
                if (!vorhanden) await TurnierkopfVm.Konflikt.ZeigenAsync(new(Konfliktgegenstand.Turnier, Geloescht: true));
                sperre.Dispose();
                await RundenSetzenAsync(instanz);
                await VorbelegungVm.InstanzSetzenAsync(instanz);
                await TeamSetzenAsync(instanz);
            },
            ex =>
            {
                // Auf dem gerade aktiven Tab anzeigen, analog dem lokalen Fehlerpfad der drei Kind-ViewModels.
                _logger.LogError(ex, "Reiter laden fehlgeschlagen (Instanz {InstanzId}, {Ausloeser}).", instanz?.Id, ausloeser);
                switch (TabKoordinator.AktivesTab)
                {
                    case TurnierkopfViewModel t: t.Fehlermeldung = Fehlertext.BereitsProtokolliert(ex); break;
                    case RundenViewModel r: r.Fehlermeldung = Fehlertext.BereitsProtokolliert(ex); break;
                    case VorbelegungViewModel v: v.Fehlermeldung = Fehlertext.BereitsProtokolliert(ex); break;
                    case TurnierteamViewModel m: m.Liste.Fehlermeldung = Fehlertext.BereitsProtokolliert(ex); break;
                }
            });
    }

    public override Task LaufendeArbeitAbwartenAsync() => TabKoordinator.DbContextSchutz.LeerlaufAbwartenAsync();

    public override async Task AktivierenAsync()
    {
        IstLadend = true;
        try
        {
            await TurnierkopfVm.StammdatenLadenAsync();
            using (_logger.Vorgang("Turniere: Turnierliste laden (Seite geöffnet)", "Turniere werden geladen …"))
                await TabKoordinator.AktivierenAsync();
        }
        finally
        {
            IstLadend = false;
        }

        // TabKoordinator.AktivierenAsync() löst den initialen Tab-Reload bewusst NICHT selbst über
        // AusgewaehlteInstanzGesetzt aus (siehe dortige Doku) — sonst gälte die Seite als "aktiv", bevor
        // der erste Reload abgeschlossen ist, UND der hier folgende explizite Aufruf würde denselben
        // Reload ein zweites Mal ausführen statt nur mitzuwarten (Root Cause von #336: der Event-Invoke
        // lief als eigener Fire-and-Forget-Durchlauf, der SequenziellMitDbContextSchutzAsync-Lock hat die
        // beiden Läufe nur nacheinander statt zusammengeführt ausgeführt — Vorbelegung baute sich danach
        // nicht mehr auf). Dieser Aufruf hier ist daher der EINZIGE initiale Reload.
        await InstanzAnKindViewModelsWeiterreichenAsync(TabKoordinator.AusgewaehlteInstanz, "Seite geöffnet");
    }

    private void RibbonEigenschaftenGeaendertMelden()
    {
        OnPropertyChanged(nameof(NeuBefehl));
        OnPropertyChanged(nameof(SpeichernBefehl));
        OnPropertyChanged(nameof(AbbrechenBefehl));
        OnPropertyChanged(nameof(LoeschenBefehl));
        OnPropertyChanged(nameof(RibbonZusatzGruppen));
        OnPropertyChanged(nameof(NeuUnterpunkte));
        OnPropertyChanged(nameof(HatStandardAktionen));
        OnPropertyChanged(nameof(HatLoeschenAktion));
        OnPropertyChanged(nameof(Bereichsbild));
        OnPropertyChanged(nameof(HatUngespeicherteAenderungen));
        OnPropertyChanged(nameof(HatVerlierbareEingaben));
    }

    // ── IRibbonAware — Wert-Delegation an das aktive Tab-Kind (analog WPF-Original TurnierDefinitionViewModel) ──
    public string RibbonTabTitel => "Turniere";
    public string? Bereichsbild => TabKoordinator.BestaetigterTabIndex switch
    {
        1 => "bereich-runden",
        2 => "bereich-vorbelegung",
        _ => "bereich-turnierkopf",
    };
    public ICommand? NeuBefehl       => (TabKoordinator.AktivesTab as IRibbonAware)?.NeuBefehl;
    public ICommand? SpeichernBefehl => (TabKoordinator.AktivesTab as IRibbonAware)?.SpeichernBefehl;
    public ICommand? AbbrechenBefehl => (TabKoordinator.AktivesTab as IRibbonAware)?.AbbrechenBefehl;
    public ICommand? LoeschenBefehl  => (TabKoordinator.AktivesTab as IRibbonAware)?.LoeschenBefehl;
    public IReadOnlyList<RibbonGruppe> RibbonZusatzGruppen
        => (TabKoordinator.AktivesTab as IRibbonAware)?.RibbonZusatzGruppen ?? [];
    public IReadOnlyList<RibbonAktion> NeuUnterpunkte
        => (TabKoordinator.AktivesTab as IRibbonAware)?.NeuUnterpunkte ?? [];
    public bool HatStandardAktionen => (TabKoordinator.AktivesTab as IRibbonAware)?.HatStandardAktionen ?? false;
    public bool HatLoeschenAktion   => (TabKoordinator.AktivesTab as IRibbonAware)?.HatLoeschenAktion ?? false;

    /// <summary>Unabhängig vom aktiven Reiter (#820) — die Änderungen bleiben beim Reiterwechsel im Speicher.</summary>
    public bool HatUngespeicherteAenderungen => _ungespeichert.Vorhanden;

    public bool HatVerlierbareEingaben => _ungespeichert.TurnierHalten;

    /// <summary>Klärt auch die ungespeicherten Änderungen: Die Rückfrage des <c>NavigationService</c> speichert nur den
    /// aktiven Reiter. Danach ist nichts mehr offen, er fragt also nicht noch einmal.</summary>
    public Task<bool> VerlassenBestaetigenAsync() => KlaerenUndListeNachziehenAsync();
}
