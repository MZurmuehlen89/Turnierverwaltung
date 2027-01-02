using Fussballturnierverwaltung.Application.Spielplan;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>
/// "Simulation"-Tab der Turnierdurchführung (#302, ersetzt den Platzhalter aus #299) — 1:1 aus
/// Wpf/ViewModels/SimulationsViewModel.cs portiert. Wichtigste WinUi-Anpassung: anders als das WPF-
/// Original (eigenständiger Menüpunkt mit eigener Instanzliste/-auswahl) ist dieser Tab Teil des
/// <see cref="TurnierdurchfuehrungViewModel"/>-Composite — die Instanz kommt daher über
/// <see cref="InstanzSetzenAsync"/> von außen (Precedent: <see cref="SpielplanViewModel.InstanzSetzenAsync"/>),
/// Runde/Spiel-Auswahl bleiben wie im Original eigene lokale Comboboxen. <see cref="MessageBox"/> →
/// <see cref="IDialogService.BestaetigenAsync"/> (kein synchroner Dialog in WinUI 3).
/// </summary>
public partial class SimulationsViewModel : ViewModelBase, IRibbonAware
{
    private readonly SimulationsService   _simulationsService;
    private readonly SpielErgebnisService _spielService;
    private readonly TurnierInstanzService _instanzService;
    private readonly IDialogService       _dialogService;
    private readonly RanglisteService     _ranglisteService;
    private readonly ILogger<SimulationsViewModel> _logger;
    private readonly IAktuellerBenutzer _benutzer;
    private readonly KonfliktViewModel _konflikt;

    private TurnierInstanz? _instanz;
    private readonly WechselUnterdrueckung _ladeUnterdrueckung = new();

    /// <summary>Reiht Runde-/Spiel-Wechsel (#338), die beiden Aktionen und — über den vom
    /// <see cref="TurnierdurchfuehrungViewModel"/> gesetzten gemeinsamen Schutz — auch Turnier-/Reiterwechsel
    /// hintereinander (#415, siehe <see cref="SpielplanViewModel.DbContextSchutz"/>). Nicht
    /// wiedereintrittsfähig — <see cref="InstanzSetzenAsync"/> läuft bereits unter dem Schutz.</summary>
    public DbContextReentrancySchutz DbContextSchutz { get; set; } = new();

    // Deckt Vorschau-Karte/Protokoll komplett ab, solange der automatische Vorauswahl-Pfad
    // (VorauswahlLadenUndSimulierenAsync, "Ausführlich simulieren"/"Spielverlauf ansehen" aus dem
    // Spielplan) läuft — ohne dieses Flag blitzten dort nacheinander das alte Protokoll des zuvor
    // betrachteten Spiels, dann kurz die Vorschau-Karte des neuen (noch unsimulierten) Spiels auf,
    // bevor das fertige Ergebnis erscheint (Nutzer-Fund beim #317-Test). Bewusst getrennt von
    // IstLadend, das eigenständig (und verschachtelt) in TurnierSpielSimulierenAsync gesetzt wird.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InhaltDeckkraft))]
    private bool _istVorauswahlLadend;

    /// <summary>Während des Vorauswahl-Ladens unsichtbar statt eingeklappt (#728): Auswahl und Bildlaufposition bleiben.</summary>
    public double InhaltDeckkraft => IstVorauswahlLadend ? 0 : 1;

    // ── Runde/Spiel-Auswahl ───────────────────────────────────────────────────

    [ObservableProperty] private TurnierInstanz? _ausgewaehlteInstanz;
    [ObservableProperty] private ObservableCollection<TurnierRunde> _runden = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatRunde))]
    private TurnierRunde? _ausgewaehlteRunde;

    public bool HatRunde => AusgewaehlteRunde is not null;

    [ObservableProperty] private ObservableCollection<SpielZeile> _spiele = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KannTurnierSpielSimulieren))]
    [NotifyPropertyChangedFor(nameof(KannTurnierErgebnisZuruecksetzen))]
    [NotifyPropertyChangedFor(nameof(AusgewaehltesSpielAbgeschlossen))]
    [NotifyPropertyChangedFor(nameof(ZeigeVorschauKarte))]
    [NotifyPropertyChangedFor(nameof(ZeigeLeerZustand))]
    private SpielZeile? _ausgewaehlteSpiel;

    // Issue #164: "Simulieren" ist immer verfügbar (auch mit vorhandenem Ergebnis) — fragt bei
    // Bedarf per Dialog nach Überschreiben, statt eine exklusiv geschaltete zweite Aktion zu
    // brauchen (siehe TurnierSpielSimulierenAsync).
    public bool KannTurnierSpielSimulieren =>
        AusgewaehlteSpiel is { IstPlatzhalterSpiel: false } && !IstLadend;

    public bool KannTurnierErgebnisZuruecksetzen =>
        AusgewaehlteSpiel is { IstPlatzhalterSpiel: false } && !IstLadend
        && AusgewaehltesSpielAbgeschlossen;

    public bool AusgewaehltesSpielAbgeschlossen => AusgewaehlteSpiel?.HatErgebnis == true;

    public bool ZeigeVorschauKarte =>
        AusgewaehlteSpiel is { IstPlatzhalterSpiel: false } && !AusgewaehltesSpielAbgeschlossen;

    public bool ZeigeLeerZustand => !HatProtokoll && !ZeigeVorschauKarte;

    // ── Protokoll ─────────────────────────────────────────────────────────────

    [ObservableProperty] private string? _protokollSpielInfo;
    // Issue #341: Spielkopf (kicker-Vorbild) statt der früheren Scoreboard-Zeilenliste; #247: Kopf und
    // Ereignisse in einer Ansicht, die SpielberichtKarte direkt bindet
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatProtokoll))]
    [NotifyPropertyChangedFor(nameof(ZeigeLeerZustand))]
    private SpielBeinAnsicht? _protokoll;

    // #247: das Wiederholungsspiel hat eine eigene Uhr und steht als zweite Karte neben dem Spiel
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatProtokollWiederholung))]
    private SpielBeinAnsicht? _protokollWiederholung;

    public bool HatProtokoll             => Protokoll is not null;
    public bool HatProtokollWiederholung => ProtokollWiederholung is not null;

    // #691: die Turnier-Simulation bleibt ein Zug, ein ausstehendes Wiederholungsspiel gibt es hier nicht –
    // SpielberichtControl bindet die Eigenschaft für den Platzhalter der Einzelspiel-Simulation mit.
    public bool ZeigeWiederholungAusstehend => false;

    // ── Status ────────────────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KannTurnierSpielSimulieren))]
    [NotifyPropertyChangedFor(nameof(KannTurnierErgebnisZuruecksetzen))]
    private bool    _istLadend;

    [ObservableProperty] private string? _fehlermeldung;

    // ── Vorauswahl (von SpielplanViewModel via TurnierdurchfuehrungViewModel gesetzt, vor
    //    InstanzSetzenAsync — siehe Klassenkommentar auf TurnierdurchfuehrungViewModel) ───────────

    public VorausgewaehlteSimulation? Vorauswahl { get; set; }

    // ── Befehle ───────────────────────────────────────────────────────────────

    public ICommand TurnierSpielSimulierenBefehl { get; }
    public ICommand ErgebnisZuruecksetzenBefehl  { get; }

    // ── IRibbonAware ──────────────────────────────────────────────────────────
    // Weder Neu/Speichern/Abbrechen haben hier eine Entsprechung (Simulieren schreibt sofort in die
    // DB, kein separater Save-Schritt). Löschen entspricht sinnvoll "Ergebnis zurücksetzen".
    public string   RibbonTabTitel  => "Simulation";
    public ICommand? NeuBefehl       => null;
    public ICommand? SpeichernBefehl => null;
    public ICommand? AbbrechenBefehl => null;
    public ICommand? LoeschenBefehl  => Darf(Berechtigung.ErgebnisseLoeschen) ? ErgebnisZuruecksetzenBefehl : null;
    public bool HatStandardAktionen => false;

    /// <summary>Die gespeicherten Spielverläufe sieht jeder, simulieren nur, wer darf (#659).</summary>
    private bool Darf(Berechtigung berechtigung) => _benutzer.Darf(berechtigung, AusgewaehlteInstanz);

    public IReadOnlyList<RibbonGruppe> RibbonZusatzGruppen => !Darf(Berechtigung.SimulationAusfuehren) ? [] :
    [
        new RibbonGruppe
        {
            Header = "Simulation",
            Aktionen =
            [
                new RibbonAktion
                {
                    Header = "Turnierspiel simulieren",
                    AutomationId = "Befehlsleiste.TurnierspielSimulieren",
                    Befehl = TurnierSpielSimulierenBefehl,
                    Symbol = Symbol.Starten,
                },
            ],
        },
    ];

    // ── Konstruktor ───────────────────────────────────────────────────────────

#pragma warning disable S107 // ein Ablauf: Spiel wählen, simulieren, Überschreiben klären, speichern und anzeigen; jeder Dienst ist ein Schritt darin (#513)
    public SimulationsViewModel(
        SimulationsService    simulationsService,
        SpielErgebnisService  spielService,
        TurnierInstanzService instanzService,
        IDialogService         dialogService,
        RanglisteService       ranglisteService,
        IAktuellerBenutzer   benutzer,
        KonfliktViewModel    konflikt,
        ILogger<SimulationsViewModel> logger)
#pragma warning restore S107
    {
        _simulationsService = simulationsService;
        _spielService       = spielService;
        _instanzService     = instanzService;
        _dialogService      = dialogService;
        _ranglisteService   = ranglisteService;
        _logger             = logger;
        _benutzer           = benutzer;
        _konflikt           = konflikt;

        TurnierSpielSimulierenBefehl = new AsyncRelayCommand(TurnierSpielSimulierenMitSchutzAsync, () => KannTurnierSpielSimulieren);
        ErgebnisZuruecksetzenBefehl  = new AsyncRelayCommand(ErgebnisZuruecksetzenAsync, () => KannTurnierErgebnisZuruecksetzen);
    }

    // ── Initialisierung ───────────────────────────────────────────────────────

    /// <summary>Von <see cref="TurnierdurchfuehrungViewModel"/> bei Instanzwechsel/Tab-Reaktivierung
    /// aufgerufen (Precedent: <see cref="SpielplanViewModel.InstanzSetzenAsync"/>). Verarbeitet zuerst
    /// eine anstehende <see cref="Vorauswahl"/> (Sprung aus dem Spielplan-Tab über "Spielverlauf
    /// ansehen"/"Ausführlich simulieren") — Precedent WPF-Original <c>AktivierenAsync</c>, hier nur mit
    /// <see cref="InstanzSetzenAsync"/> statt einer echten Navigation als Einstiegspunkt.</summary>
    public async Task InstanzSetzenAsync(TurnierInstanz? instanz)
    {
        using var vorgang = _logger.Vorgang($"Simulation: Turnier setzen (Instanz {instanz?.Id})");

        try
        {
            await InstanzLadenAsync(instanz);
        }
        catch (Exception ex)
        {
            // Sonst blieben die Spiele des vorigen Turniers stehen und ließen sich simulieren (#836).
            _logger.LogError(ex, "Simulation laden fehlgeschlagen (Instanz {InstanzId}).", instanz?.Id);
            StandVerwerfen(instanz);
            Fehlermeldung = Fehlertext.BereitsProtokolliert(ex);
        }
    }

    private void StandVerwerfen(TurnierInstanz? instanz)
    {
        _instanz = instanz;
        using (_ladeUnterdrueckung.Betreten())
        {
            AusgewaehlteInstanz = instanz;
            Runden.Clear();
            Spiele.Clear();
            AusgewaehlteRunde = null;
            AusgewaehlteSpiel = null;
        }
        LeerProtokoll();
        AktualisiereBefehle();
    }

    private async Task InstanzLadenAsync(TurnierInstanz? instanz)
    {
        if (Vorauswahl is { } v)
        {
            Vorauswahl = null;
            await VorauswahlLadenUndSimulierenAsync(instanz, v);
            return;
        }

        _instanz = instanz;

        // #317: Guard umschließt den kompletten Reload, nicht nur die Zuweisung — eine WinUI-ComboBox
        // kann SelectionChanged bei ItemsSource.Clear() über die DispatcherQueue VERZÖGERT statt
        // synchron auslösen. Feuert der Callback erst während der nachfolgenden Abfrage in
        // BeiInstanzAenderungAsync, entsteht sonst ein ungeschützter Parallelzugriff auf denselben
        // DbContext ("second operation"-Exception trotz augenscheinlich striktem Single-Thread-Ablauf,
        // siehe #317 — dort ausschließlich per Retry im Composite-ViewModel abgefangen).
        using (_ladeUnterdrueckung.Betreten())
        {
            AusgewaehlteInstanz = instanz;
            await BeiInstanzAenderungAsync();
        }
    }

    // ── Property-Reaktionen ───────────────────────────────────────────────────

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        // Auch unter der Unterdrückung: Mit dem Turnier wechseln die Rechte (#659)
        if (e.PropertyName == nameof(AusgewaehlteInstanz))
        {
            OnPropertyChanged(nameof(RibbonZusatzGruppen));
            OnPropertyChanged(nameof(LoeschenBefehl));
        }

        if (_ladeUnterdrueckung.IstAktiv) return;

        switch (e.PropertyName)
        {
            case nameof(AusgewaehlteRunde):
                // #338: zwei echte, schnell aufeinanderfolgende Runde-Auswahländerungen können sonst
                // überlappende Abfragen auf demselben DbContext auslösen ("second operation"-Exception,
                // derselbe Root Cause wie #317, hier innerhalb des Tabs statt beim Instanzwechsel).
                // istNochAktuell verwirft veraltete Zwischenauswahlen aus der Lock-Warteschlange
                // (Ruckel-Fund aus #338-Test).
                var erwarteteRundeId = AusgewaehlteRunde?.Id;
                _ = DbContextSchutz.AusfuehrenAsync(
                    BeiRundeAenderungAsync, ex => Fehlermeldung = Fehlertext.Fuer(ex),
                    istNochAktuell: () => AusgewaehlteRunde?.Id == erwarteteRundeId);
                break;
            case nameof(AusgewaehlteSpiel):
                var erwarteteSpielId = AusgewaehlteSpiel?.Id;
                _ = DbContextSchutz.AusfuehrenAsync(
                    BeiSpielAuswahlAsync, ex => Fehlermeldung = Fehlertext.Fuer(ex),
                    istNochAktuell: () => AusgewaehlteSpiel?.Id == erwarteteSpielId);
                AktualisiereBefehle();
                break;
            case nameof(IstLadend):
                AktualisiereBefehle();
                break;
        }
    }

    // ── Selektions-Handler ────────────────────────────────────────────────────

    private async Task BeiInstanzAenderungAsync()
    {
        int? vorherigeRundeId = AusgewaehlteRunde?.Id;
        Fehlermeldung = null;

        // Runden.Clear() erst NACH der Abfrage (nicht davor, Precedent: SpielplanViewModel) — sonst nullt
        // die ComboBox-Bindung AusgewaehlteRunde bereits beim Clear(), und ein Retry nach #317 (
        // "second operation"-Exception) findet beim neuen Versuch keine vorherigeRundeId mehr vor (#308).
        // Der komplette Methodenkörper läuft jetzt ohnehin innerhalb des _ladeUnterdrueckung-Fensters, das
        // InstanzSetzenAsync um diesen Aufruf legt (#317-Nachbesserung) — Clear() darf ein verzögertes
        // SelectionChanged also auch dann nicht mehr auf einen ungeschützten Fire-and-Forget-Zugriff
        // treffen lassen, wenn dieses Timing-Fenster größer als erwartet ausfällt.
        var instanz = _instanz is null ? null : await _instanzService.FindenNachIdMitRundenAsync(_instanz.Id);

        if (instanz is null)
        {
            Runden.Clear();
            await RundeUndSpielZuruecksetzenAsync();
            return;
        }

        Runden.Clear();
        foreach (var r in instanz.Runden.OrderBy(r => r.Reihenfolge))
            Runden.Add(r);

        // Reiner Tab-Wechsel ohne echten Instanzwechsel (Precedent: SpielplanViewModel.BeiInstanzAenderungAsync,
        // #307): dieselbe Runde existiert nach dem Neuladen noch — Auswahl anhand der Id wiederherstellen statt
        // sie hart zurückzusetzen. Ohne das ging z.B. eine per "Spielverlauf ansehen"/"Ausführlich simulieren"
        // gesetzte Auswahl bei jedem weiteren, redundant ausgelösten Tab-Wechsel sofort wieder verloren (#308).
        var wiederhergestellteRunde = vorherigeRundeId.HasValue
            ? Runden.FirstOrDefault(r => r.Id == vorherigeRundeId)
            : null;

        if (wiederhergestellteRunde is null)
        {
            await RundeUndSpielZuruecksetzenAsync();
            return;
        }

        RundeStillSetzen(wiederhergestellteRunde);

        await SpiellisteAktualisierenAsync();
    }

    private async Task RundeUndSpielZuruecksetzenAsync()
    {
        RundeStillSetzen(null);

        await BeiRundeAenderungAsync();
    }

    /// <summary>Setzt die Rundenauswahl, ohne das Laden der Runde auszulösen.</summary>
    private void RundeStillSetzen(TurnierRunde? runde)
    {
        using (_ladeUnterdrueckung.Betreten())
            AusgewaehlteRunde = runde;
    }

    /// <summary>Setzt die Spielauswahl, ohne das Laden des Protokolls auszulösen — der Aufrufer lädt selbst.</summary>
    private void SpielStillSetzen(SpielZeile? spiel)
    {
        using (_ladeUnterdrueckung.Betreten())
            AusgewaehlteSpiel = spiel;
    }

    private async Task BeiRundeAenderungAsync()
    {
        Spiele.Clear();
        AusgewaehlteSpiel = null;
        Fehlermeldung     = null;
        AktualisiereBefehle();

        if (AusgewaehlteRunde is null) return;
        await SpiellisteAktualisierenAsync();
    }

    // Lädt die Spielliste der aktuellen Runde neu und stellt die zuvor ausgewählte Spiel-Auswahl anhand
    // ihrer Id wieder her, statt sie hart zurückzusetzen (Precedent: SpielplanViewModel.SpiellisteAktualisierenAsync).
    private async Task SpiellisteAktualisierenAsync()
    {
        if (AusgewaehlteRunde is null) return;
        int rundeId = AusgewaehlteRunde.Id;
        int? spielId = AusgewaehlteSpiel?.Id;

        var liste = await _spielService.AlleNachRundeAsync(rundeId);
        Spiele.Clear();
        SpieleHinzufuegen(liste);

        SpielStillSetzen(spielId.HasValue ? Spiele.FirstOrDefault(s => s.Id == spielId) : null);

        await BeiSpielAuswahlAsync();
        AktualisiereBefehle();
    }

    // Wird beim manuellen Auswaehlen eines Spiels (Breadcrumb-Combobox) ausgeloest — laedt das
    // bestehende Protokoll bei bereits abgeschlossenen Spielen, sonst wird die Vorschau-Karte
    // gezeigt (ZeigeVorschauKarte). Bei programmatischen Neuzuweisungen (Simulieren/Ueberschreiben/
    // Zuruecksetzen/Vorauswahl) wird das per _ladeUnterdrueckung unterdrueckt, da diese Pfade das
    // Protokoll bereits selbst sequenziell laden.
    private async Task BeiSpielAuswahlAsync()
    {
        if (AusgewaehlteSpiel is null) { LeerProtokoll(); return; }

        if (AusgewaehlteSpiel.HatErgebnis)
            await LadeProtokollAsync(AusgewaehlteSpiel.Id);
        else
            LeerProtokoll();
    }

    // ── Turnierspiel simulieren ───────────────────────────────────────────────

    // Issue #164: "Ergebnis überschreiben" als eigener Button entfällt — bei bereits vorhandenem
    // Ergebnis fragt "Simulieren" jetzt per Dialog nach, statt eine zweite, exklusiv geschaltete
    // Aktion zu brauchen.
    private async Task TurnierSpielSimulierenMitSchutzAsync()
    {
        using var schutz = await DbContextSchutz.BetretenAsync();
        await TurnierSpielSimulierenAsync();
    }

    /// <summary>Ohne eigenen Schutz: läuft beim Sprung aus dem Spielplan innerhalb von
    /// <see cref="InstanzSetzenAsync"/>, das den Schutz bereits hält.</summary>
    private async Task TurnierSpielSimulierenAsync()
    {
        if (AusgewaehlteSpiel is null) return;

        bool ueberschreiben = AusgewaehltesSpielAbgeschlossen;
        if (ueberschreiben)
        {
            bool bestaetigt = await _dialogService.BestaetigenAsync(
                "Ergebnis überschreiben",
                "Für dieses Spiel liegt bereits ein Ergebnis vor. Neu simulieren und überschreiben?");
            if (!bestaetigt) return;
        }

        int spielId  = AusgewaehlteSpiel.Id;
        var gesehen  = AusgewaehlteSpiel.Stand;
        int? rundeId = AusgewaehlteRunde?.Id;
        Fehlermeldung = null;
        IstLadend     = true;
        LeerProtokoll();
        try
        {
            using var vorgang = _logger.Vorgang($"Simulation: Turnierspiel simulieren (Spiel {spielId})", "Spiel wird simuliert …");
            await _simulationsService.SpielSimulierenAsync(
                spielId, ueberschreiben: ueberschreiben, gesehen: gesehen);

            if (rundeId.HasValue) await SpieleNeuLadenAsync(rundeId.Value, spielId);

            await LadeProtokollAsync(spielId);
        }
        catch (KonfliktException ex)
        {
            await KonfliktZeigenAsync(ex.Konflikt, rundeId, spielId);
        }
        catch (Exception ex)
        {
            Fehlermeldung = Fehlertext.Fuer(ex);
        }
        finally
        {
            IstLadend = false;
            AktualisiereBefehle();
        }
    }

    private async Task ErgebnisZuruecksetzenAsync()
    {
        using var schutz = await DbContextSchutz.BetretenAsync();
        if (AusgewaehlteSpiel is null) return;
        int spielId  = AusgewaehlteSpiel.Id;
        var gesehen  = AusgewaehlteSpiel.Stand;
        int? rundeId = AusgewaehlteRunde?.Id;
        Fehlermeldung = null;
        IstLadend     = true;
        try
        {
            using var vorgang = _logger.Vorgang($"Simulation: Ergebnis zurücksetzen (Spiel {spielId})", "Ergebnis wird zurückgesetzt …");
            await _spielService.ErgebnisLoeschenAsync(spielId, gesehen: gesehen);

            if (rundeId.HasValue) await SpieleNeuLadenAsync(rundeId.Value, spielId);

            LeerProtokoll();
        }
        catch (KonfliktException ex)
        {
            await KonfliktZeigenAsync(ex.Konflikt, rundeId, spielId);
        }
        catch (Exception ex)
        {
            Fehlermeldung = Fehlertext.Fuer(ex);
        }
        finally
        {
            IstLadend = false;
            AktualisiereBefehle();
        }
    }

    /// <summary>Jemand war schneller (#656): zeigt den inzwischen gespeicherten Stand und sagt, was geschehen ist.</summary>
    private async Task KonfliktZeigenAsync(Konflikt konflikt, int? rundeId, int spielId)
    {
        var meldung = $"{await _konflikt.BeschreibenAsync(konflikt)} Es wurde nichts geändert.";
        try
        {
            if (rundeId.HasValue) await SpieleNeuLadenAsync(rundeId.Value, spielId);
            await BeiSpielAuswahlAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Neu laden nach einem Konflikt gescheitert (Spiel {SpielId})", spielId);
        }
        Fehlermeldung = meldung;
    }

    /// <summary>Spiele der Runde frisch aus der Datenbank, das bearbeitete Spiel bleibt gewählt; das Protokoll
    /// dazu setzt der Aufrufer.</summary>
    private async Task SpieleNeuLadenAsync(int rundeId, int spielId)
    {
        var neueSpiele = await _spielService.AlleNachRundeAsync(rundeId);
        Spiele.Clear();
        SpieleHinzufuegen(neueSpiele);
        SpielStillSetzen(Spiele.FirstOrDefault(s => s.Id == spielId));
    }

    // ── Vorauswahl: auto-laden und simulieren ─────────────────────────────────

    private async Task VorauswahlLadenUndSimulierenAsync(TurnierInstanz? instanz, VorausgewaehlteSimulation v)
    {
        if (instanz is null || instanz.Id != v.InstanzId) return;

        IstVorauswahlLadend = true;
        try
        {
            var spiel = await VorauswahlDatenLadenAsync(instanz, v);
            if (spiel is null) return;

            // Zuerst der Stand des gewählten Spiels: Lehnt der Nutzer das Überschreiben ab, bliebe sonst der Bericht
            // des zuvor betrachteten Spiels stehen (#805).
            await BeiSpielAuswahlAsync();

            // Issue #240: reine Ansicht eines bereits simulierten Spiels — kein Neu-Simulieren/Überschreiben.
            // Ohne Ergebnis (z. B. Zurücksetzen zwischen Auslösen und Verarbeiten der Navigation) bleibt es beim
            // Simulieren als Fallback.
            if (!(v.NurAnzeigen && spiel.HatErgebnis))
                await TurnierSpielSimulierenAsync();
        }
        finally
        {
            IstVorauswahlLadend = false;
        }
    }

    // #317: Instanz→Runden→Spiele-Ladevorgang hinter EINEM Suppression-Fenster statt pro Zuweisung
    // einzeln (Precedent: BeiInstanzAenderungAsync/InstanzSetzenAsync) — sonst kann ein durch
    // Runden.Clear()/Spiele.Clear() ausgelöstes, über die WinUI-DispatcherQueue VERZÖGERTES
    // SelectionChanged noch während der nächsten Abfrage dieser Kette einen ungeschützten
    // Fire-and-Forget-Zugriff auf denselben DbContext starten ("second operation"-Exception). Bewusst
    // NICHT bis LadeProtokollAsync/TurnierSpielSimulierenAsync ausgeweitet — die setzen IstLadend und
    // brauchen ihre eigene, ungebremste OnPropertyChanged-Reaktion.
    private async Task<SpielZeile?> VorauswahlDatenLadenAsync(TurnierInstanz instanz, VorausgewaehlteSimulation v)
    {
        using var unterdrueckung = _ladeUnterdrueckung.Betreten();

        _instanz = instanz;
        AusgewaehlteInstanz = instanz;

        var instanzMitRunden = await _instanzService.FindenNachIdMitRundenAsync(v.InstanzId);
        if (instanzMitRunden is null) return null;

        Runden.Clear();
        foreach (var r in instanzMitRunden.Runden.OrderBy(r => r.Reihenfolge))
            Runden.Add(r);

        var runde = Runden.FirstOrDefault(r => r.Id == v.RundeId);
        if (runde is null) return null;

        AusgewaehlteRunde = runde;

        var liste = await _spielService.AlleNachRundeAsync(v.RundeId);
        Spiele.Clear();
        SpieleHinzufuegen(liste);

        var spiel = Spiele.FirstOrDefault(s => s.Id == v.SpielId);
        if (spiel is not null)
            AusgewaehlteSpiel = spiel;

        return spiel;
    }

    // ── Protokoll ─────────────────────────────────────────────────────────────

    // Kontextzeile wie bei kicker ("Champions League 2025/26, Finale") plus Hin-/Rückspiel-Kennung
    private static string KontextZeile(Spiel spiel)
    {
        string bein = spiel.IstEntscheidungsspiel ? $", {SpielZeilenMapper.EntscheidungsspielName(spiel)}"
            : spiel.IstRueckspiel ? ", Rückspiel" : spiel.TurnierRunde?.MitRueckspiel == true ? ", Hinspiel" : "";
        string ort = spiel.AufNeutralemPlatz(spiel.TurnierRunde) ? " (neutraler Platz)" : "";
        // Issue #360: macht nachvollziehbar, warum hier ein Außenseiter öfter gewinnt.
        string ueberraschung = spiel.TurnierRunde?.Ueberraschungsfaktor is int f and > 0 ? $" · Überraschungsfaktor {f} %" : "";
        string bedeutung = SpielbedeutungOption.Zusatz(spiel.TurnierRunde?.Spielbedeutung);
        return $"{spiel.TurnierInstanz?.Name}, {spiel.TurnierRunde?.Name}{bein}{ort}{ueberraschung}{bedeutung}";
    }

    private async Task LadeProtokollAsync(int spielId)
    {
        var spiel = await _spielService.FindenNachIdMitEreignissenAsync(spielId);
        if (spiel is null) return;

        // Fügte bisher nur hinzu, ohne vorher zu leeren — beim Wechsel zwischen zwei bereits simulierten
        // Spielen (Breadcrumb-Combobox oder "Spielverlauf ansehen" aus dem Spielplan) hängten sich die
        // Einträge des neuen Spiels an die des vorherigen an, statt sie zu ersetzen.
        Protokoll = null;
        ProtokollWiederholung = null;

        var zielrunde = Runden.FirstOrDefault(r => r.Id == spiel.TurnierRundeId);
        string? Platzhalter(string? name) => zielrunde is null ? name : PlatzhalterAnzeige.Text(name, zielrunde, Runden);
        string heim     = spiel.HeimMannschaft?.Name ?? Platzhalter(spiel.HeimPlatzhalterName) ?? "?";
        string auswaerts = spiel.AuswaertsMannschaft?.Name ?? Platzhalter(spiel.AuswaertsPlatzhalterName) ?? "?";

        ProtokollSpielInfo = $"{heim} vs. {auswaerts}";

        if (spiel.Ergebnis is { } e)
        {
            string kontext = KontextZeile(spiel);
            var ergebnis = new SimulationsErgebnis(
                e.HeimToreRegulaer, e.AuswaertsToreRegulaer,
                e.HeimToreVerlaengerung, e.AuswaertsToreVerlaengerung,
                e.HeimElfmetertore, e.AuswaertsElfmetertore,
                e.EntscheidungArt, [],
                e.HalbzeitHeimTore, e.HalbzeitAuswaertsTore,
                (e.EntscheidungArt is EntscheidungArt.Losentscheid or EntscheidungArt.Muenzwurf) && e.SiegerMannschaftId is int siegerId
                    ? siegerId == spiel.HeimMannschaftId
                    : null,
                Wiederholungsergebnis.Aus(e));
            var untertitel = new UntertitelQuellen(
                m => m.Land?.Verband?.Kurzname, await _ranglisteService.LigazugehoerigkeitAbrufenAsync());
            var kopf = SpielKopf.Aus(
                kontext, new SpielSeite(spiel.HeimMannschaft, heim), new SpielSeite(spiel.AuswaertsMannschaft, auswaerts), ergebnis, untertitel);

            var ereignisse = ZeitleistenEreignis.Aus(spiel.Ereignisse, spiel.HeimMannschaftId);
            var heimSeite      = new SpielSeite(spiel.HeimMannschaft, heim);
            var auswaertsSeite = new SpielSeite(spiel.AuswaertsMannschaft, auswaerts);
            var zeilen = Zeitleiste.Erstellen(ergebnis, ereignisse, heimSeite, auswaertsSeite).ToList();
            ProtokollWiederholung = SpielBeinAnsicht.Wiederholungsspiel(
                ergebnis, ereignisse, heimSeite, auswaertsSeite, spiel.AufNeutralemPlatz(spiel.TurnierRunde), untertitel);
            Protokoll = new SpielBeinAnsicht(kopf, zeilen);
        }
    }

    private void LeerProtokoll()
    {
        ProtokollSpielInfo = null;
        Protokoll = null;
        ProtokollWiederholung = null;
    }

    // ── Hilfsmethoden ─────────────────────────────────────────────────────────

    private void AktualisiereBefehle()
    {
        ((AsyncRelayCommand)TurnierSpielSimulierenBefehl).NotifyCanExecuteChanged();
        ((AsyncRelayCommand)ErgebnisZuruecksetzenBefehl).NotifyCanExecuteChanged();
    }

    private void SpieleHinzufuegen(IReadOnlyList<Spiel> spiele)
    {
        foreach (var zeile in SpielZeilenMapper.Zeilen(spiele, AusgewaehlteRunde, Runden))
            Spiele.Add(zeile);
    }
}
