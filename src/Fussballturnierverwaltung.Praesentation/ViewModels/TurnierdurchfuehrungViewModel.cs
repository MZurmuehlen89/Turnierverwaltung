using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Microsoft.Extensions.Logging;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>
/// "Turnierdurchführung"-Seite (#299) — Composite-Shell analog <see cref="TurnierlisteViewModel"/>, teilt
/// sich die Instanzauswahl aber über <see cref="AusgewaehlteTurnierInstanzService"/> mit "Turniere" (WPF-
/// Pendant: zwei unabhängige Menüpunkte "Turnierdefinition"/"Turnierdurchführung" mit gemeinsamer Auswahl).
/// Anders als die permanente Instanzliste in <see cref="TurnierlisteViewModel"/> (dort Kernnavigation der
/// Seite) nutzt diese Seite eine kompakte Kopfzeile mit Dialog-Auswahl (Precedent: WPF-Original
/// <c>TurnierAuswahlView</c>/<c>TurnierAuswahlDialog</c>) — Nutzerfeedback aus dem #300-Test: die permanente
/// Liste nahm hier unverhältnismäßig viel Platz gegenüber dem eigentlichen Arbeitsbereich ein, und der
/// Vorlagen/Turniere-Umschalter ergibt in der Turnierdurchführung ohnehin keinen Sinn (Vorlagen haben keine
/// Auslosung/Spielplan/Simulation) — <see cref="TurnierTabKoordinator.NurVorlagenAnzeigen"/> bleibt hier
/// daher dauerhaft auf dem Default <c>false</c>, ohne UI dafür.
///
/// Vier Fach-Tabs: #300 (Auslosung), #301 (Spielplan &amp; Baum), #302 (Simulation), #327 (Statistik).
/// </summary>
public partial class TurnierdurchfuehrungViewModel : ViewModelBase, IRibbonAware, IHatUngespeicherteAenderungen, IVerlassenBestaetigen, IHatBereichsbild,
    IVerlierbareEingaben
{
    private readonly IDialogService _dialogService;
    private readonly ILogger<TurnierdurchfuehrungViewModel> _logger;

    public AuslosungViewModel AuslosungTab { get; }
    public SpielplanUndBaumViewModel SpielplanUndBaumTab { get; }
    public SimulationsViewModel SimulationTab { get; }
    public StatistikViewModel StatistikTab { get; }

    public TurnierTabKoordinator TabKoordinator { get; }

    /// <summary>Bis das erste Turnier geladen ist: Vorher wäre „Kein Turnier gewählt“ falsch (#801).</summary>
    public bool IstLadend { get; private set => SetProperty(ref field, value); } = true;

#pragma warning disable S107 // setzt die vier Reiter der Turnierdurchführung unter einer Turnierauswahl zusammen (#513)
    public TurnierdurchfuehrungViewModel(
        TurnierInstanzService service,
        AusgewaehlteTurnierInstanzService turnierAuswahlService,
        TurnierGruppenzustand gruppenzustand,
        AuslosungViewModel auslosungTab,
        SpielplanUndBaumViewModel spielplanUndBaumTab,
        SimulationsViewModel simulationTab,
        StatistikViewModel statistikTab,
        IDialogService dialogService,
        ILogger<TurnierdurchfuehrungViewModel> logger)
#pragma warning restore S107
    {
        _dialogService = dialogService;
        _logger = logger;
        AuslosungTab = auslosungTab;
        SpielplanUndBaumTab = spielplanUndBaumTab;
        SimulationTab = simulationTab;
        StatistikTab = statistikTab;

        TabKoordinator = new TurnierTabKoordinator(service, [AuslosungTab, SpielplanUndBaumTab, SimulationTab, StatistikTab], turnierAuswahlService, gruppenzustand: gruppenzustand);

        AuslosungTab.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(AuslosungViewModel.HatVerlierbareEingaben))
                OnPropertyChanged(nameof(HatVerlierbareEingaben));
        };

        DbContextSchutzWeitergeben();

        // Alle drei Tabs SEQUENZIELL innerhalb EINES Fire-and-Forget-Aufrufs statt eigenständiger
        // (Testfund: paralleles Fire-and-Forget mit DB-Zugriff auf denselben scoped DbContext löste eine
        // stille "A second operation was started on this context instance"-Exception aus — der Spielplan-Tab
        // brach seinen Runden-Ladevorgang lautlos ab, sobald der Auslosungs-Tab gleichzeitig auf demselben
        // DbContext arbeitete). Nachbesserung #308: das war nur die halbe Miete — auch ZWEI dieser
        // Fire-and-Forget-Ketten selbst können sich überlappen (z.B. schneller Tab-Wechsel während der
        // vorige Durchlauf noch lädt), mit demselben Symptom.
        // TabKoordinator.SequenziellMitDbContextSchutzAsync serialisiert sie (#189-Nebenfund: dieselbe
        // Absicherung wurde für TurnierlisteViewModel gebraucht — beide teilen sich deshalb jetzt diese
        // gemeinsame Basis im Koordinator statt eigener Kopien).
        TabKoordinator.AusgewaehlteInstanzGesetzt += instanz => _ = InstanzAnAlleTabsSequenziellSetzenAsync(instanz, "Turnierwechsel");

        // Ein reiner Tab-Wechsel ist in WinUi (anders als in WPF, siehe TurnierTabKoordinator.AktiverTabGewechselt-
        // Doku) keine eigene Navigation und lädt daher nichts automatisch neu — Daten, die sich in einem anderen
        // Tab geändert haben (z.B. Spielplan-Neugenerierung nach einer Auslosung), blieben beim Zurückwechseln
        // sonst veraltet stehen (Fund aus #301-Testsession). Alle Tabs neu setzen statt nur das Ziel-Tab, analog
        // InstanzAnAlleTabsSequenziellSetzenAsync (vermeidet den bekannten Parallel-DbContext-Bug aus #300/#301).
        TabKoordinator.AktiverTabGewechselt += (_, _) =>
            _ = InstanzAnAlleTabsSequenziellSetzenAsync(TabKoordinator.AusgewaehlteInstanz, "Reiterwechsel");

        TabKoordinator.AktivesTabZustandGeaendert += (_, _) => RibbonEigenschaftenGeaendertMelden();

        // Reiterwechsel weg von einer laufenden TV-Ziehung (#406), einem geänderten Teilnehmerpool (#576) oder einem
        // nicht gespeicherten Ergebnis (#803) erst nach Rückfrage — der Wechsel setzt alle Reiter neu.
        TabKoordinator.TabVerlassenBestaetigen = tab =>
            tab == AuslosungTab ? AuslosungTab.VerlassenBestaetigtAsync()
            : tab == SpielplanUndBaumTab ? SpielplanVerlassenKlaerenAsync()
            : Task.FromResult(true);

        // Nachbesserung zu #163 (WPF-Original TurnierDurchfuehrungViewModel): "Ausführlich simulieren"/
        // "Spielverlauf ansehen" im Spielplan-Tab wechselt nur auf den Simulation-Tab derselben, bereits
        // offenen Turnierdurchführung-Seite statt eine eigene Navigation auszulösen. Die Vorauswahl wird
        // VOR dem Tab-Wechsel gesetzt und von SimulationsViewModel.InstanzSetzenAsync verarbeitet — der
        // Tab-Wechsel selbst löst über AktiverTabGewechselt (oben) ohnehin einen sequenziellen
        // InstanzSetzenAsync-Durchlauf aller Tabs aus, ein zusätzlicher paralleler Aufruf hier würde den
        // bekannten Parallel-DbContext-Bug aus #300/#301 erneut riskieren.
        SpielplanUndBaumTab.AusfuehrlicheSimulationAngefordert += (_, vorauswahl) =>
        {
            SimulationTab.Vorauswahl = vorauswahl;
            TabKoordinator.AktiverTabIndex = Array.IndexOf(TabKoordinator.Tabs, SimulationTab);
        };

        // #324: „Statistik anzeigen“ im Spielplan wechselt in den Statistik-Reiter — wie oben Vorauswahl vor dem
        // Wechsel, der folgende Ladedurchlauf lädt die Spiele und wählt die Mannschaft. Umgekehrt zeigt „Alle Spiele“
        // aus der Statistik die Mannschaftsansicht des Spielplans; die Wahl reiht sich über den DbContext-Schutz
        // hinter den Ladedurchlauf des Reiterwechsels ein.
        SpielplanUndBaumTab.MannschaftsStatistikAngefordert += (_, mannschaftId) =>
        {
            StatistikTab.MannschaftVorauswaehlen(mannschaftId);
            TabKoordinator.AktiverTabIndex = Array.IndexOf(TabKoordinator.Tabs, StatistikTab);
        };
        StatistikTab.MannschaftsSpieleAngefordert += (sender, mannschaftId) =>
        {
            TabKoordinator.AktiverTabIndex = Array.IndexOf(TabKoordinator.Tabs, SpielplanUndBaumTab);
            _ = SpielplanUndBaumTab.MannschaftsSpieleAnzeigenAsync(mannschaftId);
        };
    }

    // Aktionen aller Reiter reihen sich hinter Turnier-/Reiterwechsel ein und umgekehrt (#413, #415).
    private void DbContextSchutzWeitergeben()
    {
        AuslosungTab.DbContextSchutz = TabKoordinator.DbContextSchutz;
        SpielplanUndBaumTab.SpielplanVm.DbContextSchutz = TabKoordinator.DbContextSchutz;
        SpielplanUndBaumTab.TurnierBaumVm.Tabellen.DbContextSchutz = TabKoordinator.DbContextSchutz;
        SimulationTab.DbContextSchutz = TabKoordinator.DbContextSchutz;
        StatistikTab.TabellenVerlauf.DbContextSchutz = TabKoordinator.DbContextSchutz;
        StatistikTab.MannschaftsVerlauf.DbContextSchutz = TabKoordinator.DbContextSchutz;
    }

    /// <summary>Öffnet den Turnier-Auswahl-Dialog (Precedent: WPF <c>TurnierAuswahlDialog</c>) — Auswahl
    /// wirkt sofort (analog zur Live-Selektion in jeder anderen Liste dieser App), "Schließen" beendet nur
    /// den Dialog, es gibt keinen separaten Bestätigen/Abbrechen-Schritt.</summary>
    [RelayCommand]
    private async Task TurnierWaehlenAsync()
    {
        // Vor dem Öffnen fragen, nicht erst bei der Auswahl: der Auswahl-Dialog ist selbst ein ContentDialog,
        // und davon kann nur einer gleichzeitig offen sein (#406).
        if (!await AuslosungTab.VerlassenBestaetigtAsync()) return;
        if (!await SpielplanUndBaumTab.SpielplanVm.EingabeVorWechselKlaerenAsync()) return;

        await _dialogService.TurnierAuswahlAnzeigenAsync(TabKoordinator);
    }

    /// <summary>Bleibt der Nutzer im Spielplan, findet ein angeforderter Sprung nicht statt: Seine Vorauswahl startete
    /// sonst beim nächsten Wechsel ungefragt eine Simulation.</summary>
    private async Task<bool> SpielplanVerlassenKlaerenAsync()
    {
        if (await SpielplanUndBaumTab.SpielplanVm.EingabeVorWechselKlaerenAsync()) return true;

        SimulationTab.Vorauswahl = null;
        StatistikTab.VorauswahlVerwerfen();
        return false;
    }

    public override Task LaufendeArbeitAbwartenAsync() => TabKoordinator.DbContextSchutz.LeerlaufAbwartenAsync();

    public override async Task AktivierenAsync()
    {
        try { await ErstmalsLadenAsync(); }
        finally { IstLadend = false; }
    }

    private async Task ErstmalsLadenAsync()
    {
        await AuslosungTab.RanglistenLadenAsync();
        await TabKoordinator.AktivierenAsync();

        // TabKoordinator.AktivierenAsync() löst den initialen Tab-Reload bewusst NICHT selbst über
        // AusgewaehlteInstanzGesetzt aus (siehe dortige Doku) — sonst gälte die Seite als "aktiv", bevor
        // der erste Reload abgeschlossen ist, UND der hier folgende explizite Aufruf würde denselben
        // Reload ein zweites Mal ausführen statt nur mitzuwarten (Root Cause von #336, siehe
        // TurnierlisteViewModel.AktivierenAsync für Details). Dieser Aufruf hier ist daher der EINZIGE
        // initiale Reload.
        await InstanzAnAlleTabsSequenziellSetzenAsync(TabKoordinator.AusgewaehlteInstanz, "Seite geöffnet");
    }

    private Task InstanzAnAlleTabsSequenziellSetzenAsync(TurnierInstanz? instanz, string ausloeser) =>
        TabKoordinator.SequenziellMitDbContextSchutzAsync(
            async () =>
            {
                using var vorgang = _logger.Vorgang($"Turnierdurchführung: alle Reiter laden (Instanz {instanz?.Id}, {ausloeser})", "Turnier wird geladen …");
                await AuslosungTab.InstanzSetzenAsync(instanz);
                await SpielplanUndBaumTab.InstanzSetzenAsync(instanz);
                await SimulationTab.InstanzSetzenAsync(instanz);
                await StatistikTab.InstanzSetzenAsync(instanz, istAktiv: TabKoordinator.AktivesTab == StatistikTab);
            },
            ex =>
            {
                // Dieser Aufruf läuft als Fire-and-Forget (_ = ...) ohne Awaiter — eine Exception hier
                // verschwand bisher spurlos (z.B. Runden.Clear() bereits ausgeführt, danach Abbruch mitten
                // im Reload → leere Rundenliste ohne jede Fehlermeldung). Auf dem gerade aktiven Tab
                // anzeigen, analog den lokalen Fehlerpfaden der drei Fach-ViewModels.
                _logger.LogError(ex, "Reiter laden fehlgeschlagen (Instanz {InstanzId}, {Ausloeser}).", instanz?.Id, ausloeser);
                switch (TabKoordinator.AktivesTab)
                {
                    case AuslosungViewModel a: a.Fehlermeldung = Fehlertext.BereitsProtokolliert(ex); break;
                    case SpielplanUndBaumViewModel s: s.SpielplanVm.Fehlermeldung = Fehlertext.BereitsProtokolliert(ex); break;
                    case SimulationsViewModel sim: sim.Fehlermeldung = Fehlertext.BereitsProtokolliert(ex); break;
                    case StatistikViewModel stat: stat.LadefehlerMelden(Fehlertext.BereitsProtokolliert(ex)); break;
                }
            });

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
    }

    // ── IRibbonAware — Wert-Delegation an das aktive Tab-Kind (analog TurnierlisteViewModel) ──
    public string RibbonTabTitel => "Turnierdurchführung";
    public string? Bereichsbild => TabKoordinator.BestaetigterTabIndex switch
    {
        1 => "bereich-spielplan",
        2 => "bereich-simulation",
        3 => "bereich-statistik",
        _ => "bereich-auslosung",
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

    public bool HatUngespeicherteAenderungen
        => (TabKoordinator.AktivesTab as IHatUngespeicherteAenderungen)?.HatUngespeicherteAenderungen ?? false;

    /// <summary>Geänderter Teilnehmerpool oder begonnene Ziehung von Hand zählen nicht als „ungespeichert“ (die Seite fragt
    /// selbst), gingen aber beim Schließen des Browsers verloren (#801, #802).</summary>
    public bool HatVerlierbareEingaben => AuslosungTab.HatVerlierbareEingaben;

    public Task<bool> VerlassenBestaetigenAsync() => AuslosungTab.VerlassenBestaetigtAsync();
}
