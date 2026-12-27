using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Infrastructure.Wartung;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.WinUi.Helpers;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;

namespace Fussballturnierverwaltung.WinUi.ViewModels;

/// <summary>Issue #370: Seite "Datenbankwartung" — zeigt den Migrationsstand und führt per Hand denselben
/// Ablauf wie beim App-Start aus (Migrationen einspielen + fehlende Stammdaten ergänzen). Ergebnis als
/// Protokoll auf der Seite statt Dialog/Erfolgsmeldung. Ort für das spätere Zurücksetzen (#371).
/// Seit #49 auch die Verbindung zu PostgreSQL: Speichern prüft sie und startet das Programm neu.
/// Seit #43 Sichern und Wiederherstellen auf Knopfdruck (Kind-ViewModel <see cref="SicherungViewModel"/>).</summary>
public partial class DatenbankwartungViewModel : ViewModelBase, IRibbonAware, IHatBereichsbild
{
    private readonly DatenbankWartungService _wartung;
    private readonly Ablaufprotokoll _ablaufprotokoll;
    private readonly BeendenRueckfrage _beenden;

    // ── Status ────────────────────────────────────────────────────────────────

    [ObservableProperty] private string? _postgreSqlVersion;
    [ObservableProperty] private string? _migrationsStand;
    [ObservableProperty] private bool    _istLadend;
    [ObservableProperty] private string? _fehlermeldung;

    // ── Protokoll der letzten Prüfung ─────────────────────────────────────────

    [ObservableProperty] private string? _letztePruefung;
    public ObservableCollection<string> ProtokollZeilen { get; } = [];

    public AsyncRelayCommand PruefenBefehl { get; }

    // ── Verbindung (#49) ──────────────────────────────────────────────────────

    public VerbindungsFormularViewModel Verbindung { get; }
    public AsyncRelayCommand VerbindungSpeichernBefehl { get; }
    public RelayCommand VerbindungAbbrechenBefehl { get; }

    // ── Sicherung (#43) ───────────────────────────────────────────────────────

    public SicherungViewModel Sicherung { get; }

    // ── Ablaufprotokoll (#413) ────────────────────────────────────────────────

    /// <summary>Schreibt Nutzeraktionen, Wechsel und Ladevorgänge mit Dauer ins Log; wirkt sofort.</summary>
    public bool AblaufprotokollAktiv
    {
        get => _ablaufprotokoll.IstAktiv;
        set
        {
            if (value == _ablaufprotokoll.IstAktiv) return;
            _ablaufprotokoll.IstAktiv = value;
            OnPropertyChanged();
        }
    }

    public string LogOrdner { get; }

    // ── IRibbonAware ──────────────────────────────────────────────────────────

    public string   RibbonTabTitel      => "Datenbankwartung";
    public string?  Bereichsbild        => "bereich-wartung";
    public ICommand? NeuBefehl          => null;
    public ICommand? SpeichernBefehl    => null;
    public ICommand? AbbrechenBefehl    => null;
    public ICommand? LoeschenBefehl     => null;
    public bool     HatStandardAktionen => false;
    public bool     HatLoeschenAktion   => false;

    public IReadOnlyList<RibbonGruppe> RibbonZusatzGruppen =>
    [
        new RibbonGruppe
        {
            Header = "Verbindung",
            Aktionen =
            [
                new RibbonAktion
                {
                    Header = "Speichern", AutomationId = "Befehlsleiste.VerbindungSpeichern", Befehl = VerbindungSpeichernBefehl, Symbol = Symbol.Speichern
                },
                new RibbonAktion
                {
                    Header = "Abbrechen", AutomationId = "Befehlsleiste.VerbindungAbbrechen", Befehl = VerbindungAbbrechenBefehl, Symbol = Symbol.Rueckgaengig
                },
            ]
        },
        new RibbonGruppe
        {
            Header = "Datenbank",
            Aktionen =
            [
                new RibbonAktion
                {
                    Header = "Prüfen / ergänzen", AutomationId = "Befehlsleiste.PruefenErgaenzen", Befehl = PruefenBefehl, Symbol = Symbol.Pruefen
                },
            ]
        },
        new RibbonGruppe
        {
            Header = "Sicherung",
            Aktionen =
            [
                new RibbonAktion
                {
                    Header = "Sichern", AutomationId = "Befehlsleiste.Sichern", Befehl = Sicherung.SichernBefehl, Symbol = Symbol.Sichern
                },
                new RibbonAktion
                {
                    Header = "Wiederherstellen", AutomationId = "Befehlsleiste.Wiederherstellen", Befehl = Sicherung.WiederherstellenBefehl, Symbol = Symbol.Wiederherstellen
                },
                new RibbonAktion
                {
                    Header = "Ordner öffnen", AutomationId = "Befehlsleiste.SicherungsordnerOeffnen", Befehl = Sicherung.OrdnerOeffnenBefehl, Symbol = Symbol.OrdnerOeffnen
                },
            ]
        },
    ];

    public DatenbankwartungViewModel(
        DatenbankWartungService wartung, Ablaufprotokoll ablaufprotokoll,
        VerbindungsFormularViewModel verbindung, SicherungViewModel sicherung, BeendenRueckfrage beenden)
    {
        _beenden = beenden;
        _wartung = wartung;
        _ablaufprotokoll = ablaufprotokoll;
        LogOrdner = Datenpfade.Logs;
        // Erst die Kind-ViewModels, dann die Befehle, deren Lambdas sie lesen, zuletzt die Abonnements (#516)
        Verbindung = verbindung;
        Sicherung = sicherung;
        PruefenBefehl = new AsyncRelayCommand(PruefenUndErgaenzenAsync, () => !IstLadend && !Sicherung.Laeuft);
        VerbindungSpeichernBefehl = new AsyncRelayCommand(VerbindungSpeichernAsync,
            () => Verbindung.KannUebernehmen && !Sicherung.Laeuft);
        VerbindungAbbrechenBefehl = new RelayCommand(Verbindung.Laden, () => Verbindung.IstGeaendert && !Verbindung.Laeuft);
        Sicherung.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(SicherungViewModel.Laeuft)) return;
            PruefenBefehl.NotifyCanExecuteChanged();
            VerbindungSpeichernBefehl.NotifyCanExecuteChanged();
        };
        Verbindung.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(VerbindungsFormularViewModel.KannUebernehmen) or nameof(VerbindungsFormularViewModel.IstGeaendert))
            {
                VerbindungSpeichernBefehl.NotifyCanExecuteChanged();
                VerbindungAbbrechenBefehl.NotifyCanExecuteChanged();
            }
        };
    }

    // Ohne „Sichern“: pg_dump läuft als eigener Prozess weiter, der Seitenwechsel braucht nicht darauf zu warten
    protected override IReadOnlyList<IAsyncRelayCommand> BefehleMitDatenbankzugriff =>
        [PruefenBefehl, Sicherung.WiederherstellenBefehl];

    public override async Task AktivierenAsync()
    {
        Sicherung.Laden();
        await StatusLadenAsync();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IstLadend))
            PruefenBefehl.NotifyCanExecuteChanged();
    }

    private async Task StatusLadenAsync()
    {
        try
        {
            var status = await _wartung.StatusAbrufenAsync();
            PostgreSqlVersion = status.Version;
            MigrationsStand = status.AusstehendeMigrationen.Count == 0
                ? $"{status.AnzahlEingespielteMigrationen} eingespielt, keine ausstehend"
                : $"{status.AnzahlEingespielteMigrationen} eingespielt, {status.AusstehendeMigrationen.Count} ausstehend";
        }
        catch (Exception ex)
        {
            Fehlermeldung = $"Datenbankstatus konnte nicht ermittelt werden: {ex.Message}";
        }
    }

    private async Task PruefenUndErgaenzenAsync()
    {
        Fehlermeldung = null;
        IstLadend = true;
        try
        {
            var ergebnis = await _wartung.PruefenUndErgaenzenAsync();

            ProtokollZeilen.Clear();
            if (ergebnis.EingespielteMigrationen.Count > 0)
                ProtokollZeilen.Add($"{ergebnis.EingespielteMigrationen.Count} Migration(en) eingespielt: "
                    + string.Join(", ", ergebnis.EingespielteMigrationen));
            foreach (var eintrag in ergebnis.StammdatenErgaenzungen)
                ProtokollZeilen.Add($"{eintrag.Anzahl} {eintrag.Text}");
            if (ProtokollZeilen.Count == 0)
                ProtokollZeilen.Add("Datenbank und Stammdaten sind vollständig — nichts ergänzt.");

            LetztePruefung = $"Letzte Prüfung: {DateTime.Now:dd.MM.yyyy HH:mm:ss}";
        }
        catch (Exception ex)
        {
            Fehlermeldung = $"Prüfen/Ergänzen fehlgeschlagen: {ex.Message}";
        }
        finally
        {
            IstLadend = false;
        }

        await StatusLadenAsync();
    }

    private async Task VerbindungSpeichernAsync()
    {
        // Speichern startet die App neu: erst fragen (#52, K7), ungespeichert ist auf dieser Seite sonst nichts
        if (await _beenden.ErlaubtAsync(ungespeichert: false) && await Verbindung.UebernehmenAsync())
            Verbindung.Fehlermeldung = AppNeustart.Ausfuehren("die Verbindung ist gespeichert.");
    }
}
