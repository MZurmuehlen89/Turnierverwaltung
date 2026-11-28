using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Ranglisten.Eingaben;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.WinUi.Dialoge;
using Fussballturnierverwaltung.WinUi.Helpers;
using Fussballturnierverwaltung.WinUi.Navigation;
using Fussballturnierverwaltung.WinUi.Ribbon;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;

namespace Fussballturnierverwaltung.WinUi.ViewModels;

public partial class RanglistenViewModel : ViewModelBase, IRibbonAware, IHatUngespeicherteAenderungen, IHatBereichsbild
{
    private readonly RanglisteService _service;
    private readonly MannschaftService _mannschaftService;
    private readonly VerbandService _verbandService;
    private readonly LandService _landService;
    private readonly IDialogService _dialogService;
    private readonly ILogger<RanglistenViewModel> _logger;
    private int _populiertGerade;

    // ── Liste ─────────────────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RanglistenGefiltert))]
    private ObservableCollection<Rangliste> _ranglisten = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RanglistenGefiltert))]
    private string _suchbegriff = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoeschenCommand))]
    private Rangliste? _ausgewaehltes;

    // ── Formular-Zustand ──────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SpeichernCommand))]
    [NotifyCanExecuteChangedFor(nameof(AbbrechenCommand))]
    [NotifyCanExecuteChangedFor(nameof(LoeschenCommand))]
    private bool _formularAktiv;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SpeichernCommand))]
    [NotifyCanExecuteChangedFor(nameof(AbbrechenCommand))]
    private bool _isDirty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoeschenCommand))]
    [NotifyPropertyChangedFor(nameof(ArtWaehlbar))]
    private bool _istNeuModus;

    [ObservableProperty] private bool _istLadend;
    [ObservableProperty] private string? _fehlermeldung;

    // ── Basisdaten ────────────────────────────────────────────────────────────
    [ObservableProperty] private string _name = "";
    // CalendarDatePicker liefert DateTimeOffset?; leer gespeichert = heute.
    [ObservableProperty] private DateTimeOffset? _datum = DateTimeOffset.Now.Date;
    [ObservableProperty] private string _quelle = "";

    // ── Art (#729): Mannschaften oder Länder; beim Anlegen wählbar, danach fest ──
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ArtAuswahl), nameof(MitLigapyramide))]
    private RanglistenArt _art = RanglistenArt.Mannschaften;

    public static IReadOnlyList<RanglistenArtOption> ArtOptionen { get; } = RanglistenArtOption.Alle;

    // WinUI-ComboBox schreibt beim Laden bzw. beim Tausch der ItemsSource null über TwoWay zurück (siehe
    // RanglistenEintraegeViewModel.MannschaftVerbandFilterAuswahl): null wird verworfen, die Anzeige wiederhergestellt.
    public RanglistenArtOption? ArtAuswahl
    {
        get => RanglistenArtOption.Fuer(Art);
        set
        {
            if (value is not null) Art = value.Art;
            else Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()?.TryEnqueue(
                Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => OnPropertyChanged(nameof(ArtAuswahl)));
        }
    }

    public bool ArtWaehlbar => RanglistenArtRegel.Waehlbar(IstNeuModus, Eintragsliste.Eintraege.Count);

    /// <summary>Liga-Abschnitte, Profigrenze und Pokalsieger gibt es nur bei Mannschafts-Ranglisten.</summary>
    public bool MitLigapyramide => Art == RanglistenArt.Mannschaften;

    // ── Ligapyramide ──────────────────────────────────────────────────────────
    public LigapyramideViewModel Ligapyramide { get; } = new();

    // ── Einträge ──────────────────────────────────────────────────────────────
    public RanglistenEintraegeViewModel Eintragsliste { get; } = new();

    // ── Berechnete Listen ─────────────────────────────────────────────────────
    public IEnumerable<Rangliste> RanglistenGefiltert => Ranglisten
        .Where(r => string.IsNullOrWhiteSpace(Suchbegriff)
            || r.Name.Contains(Suchbegriff, StringComparison.OrdinalIgnoreCase));

    // Wird in OnPropertyChanged mit RanglistenGefiltert nachgezogen (alle Quellen automatisch).
    public string AnzahlText => DatensatzAnzahl.Text(
        RanglistenGefiltert.Count(), Ranglisten.Count, !string.IsNullOrWhiteSpace(Suchbegriff),
        "Rangliste", "Ranglisten");

    private static readonly HashSet<string> _formFelder = [nameof(Name), nameof(Datum), nameof(Quelle), nameof(Art)];

    // ── IRibbonAware ──────────────────────────────────────────────────────────
    public string RibbonTabTitel => "Ranglisten";
    public string? Bereichsbild => "bereich-ranglisten";
    public ICommand NeuBefehl => NeuCommand;
    public ICommand SpeichernBefehl => SpeichernCommand;
    public ICommand AbbrechenBefehl => AbbrechenCommand;
    public ICommand LoeschenBefehl => LoeschenCommand;

    public IReadOnlyList<RibbonGruppe> RibbonZusatzGruppen => [];

    public RanglistenViewModel(
        RanglisteService service,
        MannschaftService mannschaftService,
        VerbandService verbandService,
        LandService landService,
        IDialogService dialogService,
        ILogger<RanglistenViewModel> logger)
    {
        _service = service;
        _mannschaftService = mannschaftService;
        _verbandService = verbandService;
        _landService = landService;
        _dialogService = dialogService;
        _logger = logger;
        Eintragsliste.Geaendert += (_, _) => { if (_populiertGerade == 0) IsDirty = true; };
        Ligapyramide.Geaendert += (_, _) =>
        {
            if (_populiertGerade == 0) IsDirty = true;
            SpeichernCommand.NotifyCanExecuteChanged();
        };
        Ligapyramide.AbschnitteGeaendert += (_, _) => Eintragsliste.AbschnitteSetzen(Ligapyramide.Uebersicht());
        Eintragsliste.Eintraege.CollectionChanged += (_, _) =>
        {
            Ligapyramide.EintragsAnzahlSetzen(Eintragsliste.Eintraege.Count);
            OnPropertyChanged(nameof(ArtWaehlbar));
        };
    }

    public override async Task AktivierenAsync() => await LadenAsync();

    private async Task LadenAsync()
    {
        IstLadend = true;
        try
        {
            var ranglisten   = await _service.AlleAbrufenAsync();
            var mannschaften = await _mannschaftService.AlleAbrufenMitLandAsync();
            var verbaende    = await _verbandService.AlleAbrufenAsync();
            var laender      = await _landService.AlleAbrufenMitVerbandAsync();
            Ranglisten = new ObservableCollection<Rangliste>(ranglisten);
            Eintragsliste.StammdatenSetzen(mannschaften, laender, verbaende);
            Ligapyramide.StammdatenSetzen(mannschaften);
        }
        finally
        {
            IstLadend = false;
        }
    }

    partial void OnAusgewaehltesChanged(Rangliste? value) => FormularAusFuellenMit(value);

    // Die Art ändert sich beim Laden (dann ohne Folgen) oder durch die Wahl beim Anlegen: die Eintragsliste richtet
    // sich danach aus, und die Ligapyramide wird geleert, damit verborgene Fehler dort das Speichern nicht sperren.
    partial void OnArtChanged(RanglistenArt value)
    {
        Eintragsliste.Art = value;
        if (_populiertGerade == 0) Ligapyramide.Laden(null);
    }

    private void FormularAusFuellenMit(Rangliste? rangliste)
    {
        _populiertGerade++;
        try
        {
            if (rangliste is null)
            {
                FormularAktiv = false;
                IstNeuModus = false;
                Art = RanglistenArt.Mannschaften;
                Name = Quelle = "";
                Ligapyramide.Laden(null);
                Datum = DateTimeOffset.Now.Date;
                Eintragsliste.Laden([], []);
            }
            else
            {
                FormularAktiv = true;
                IstNeuModus = false;
                Art = rangliste.Art;
                Name = rangliste.Name;
                Datum = new DateTimeOffset(rangliste.Datum.ToDateTime(TimeOnly.MinValue));
                Quelle = rangliste.Quelle;
                Ligapyramide.Laden(rangliste);
                Eintragsliste.Laden(Zeilen(rangliste), Ligapyramide.Uebersicht());
            }
            IsDirty = false;
            Fehlermeldung = null;
        }
        finally
        {
            _populiertGerade--;
        }
    }

    private static IEnumerable<RanglistenEintragZeile> Zeilen(Rangliste rangliste) =>
        rangliste.Art == RanglistenArt.Laender
            ? rangliste.LandEintraege.OrderBy(e => e.Rang).Select(e => new RanglistenEintragZeile
            {
                Objekt     = AuswahlObjekt.Aus(e.Land),
                Rang       = e.Rang,
                PunkteText = RanglistenPunkte.Formatieren(e.Punkte, rangliste.Art)
            })
            : rangliste.Eintraege.OrderBy(e => e.Rang).Select(e => new RanglistenEintragZeile
            {
                Objekt     = AuswahlObjekt.Aus(e.Mannschaft),
                Rang       = e.Rang,
                PunkteText = RanglistenPunkte.Formatieren(e.Punkte, rangliste.Art)
            });

    // ── Ribbon-Befehle ────────────────────────────────────────────────────────

    [RelayCommand]
    private void Neu()
    {
        _populiertGerade++;
        try
        {
            Ausgewaehltes = null;
            FormularAktiv = true;
            IstNeuModus = true;
            Art = RanglistenArt.Mannschaften;
            Name = Quelle = "";
            Ligapyramide.Laden(null);
            Datum = DateTimeOffset.Now.Date;
            Eintragsliste.Laden([], []);
            Fehlermeldung = null;
        }
        finally
        {
            _populiertGerade--;
        }
        IsDirty = true;
    }

    [RelayCommand(CanExecute = nameof(KannSpeichern))]
    private async Task Speichern()
    {
        // Als Vorgang, weil die Seite danach neu lädt: Ladeanzeige und „Bereit“ für GUI-Tests folgen nur offenen
        // Vorgängen – ohne ihn arbeitete ein Test schon im Formular, das das Neuladen gleich wieder überschrieb (#535)
        using var vorgang = _logger.Vorgang($"Ranglisten: speichern ({Name})", "Rangliste wird gespeichert …");
        Fehlermeldung = null;
        try
        {
            var datum = DateOnly.FromDateTime((Datum ?? DateTimeOffset.Now).Date);
            var laender = Art == RanglistenArt.Laender;
            List<RanglistenEintragEingabe> eintraege = laender ? [] : Eintragsliste.Eintraege
                .Select(z => new RanglistenEintragEingabe(z.Objekt.Id, z.Rang, (int?)RanglistenPunkte.Lesen(z.PunkteText, Art)))
                .ToList();
            var landEintraege = laender ? Eintragsliste.Eintraege
                .Select(z => new LandRanglistenEintragEingabe(z.Objekt.Id, z.Rang, RanglistenPunkte.Lesen(z.PunkteText, Art)))
                .ToList() : null;
            // Länder-Ranglisten haben keine Ligapyramide: weder Abschnitte noch Profigrenze noch Pokalsieger.
            var profigrenze = laender ? null : Ligapyramide.ProfigrenzeOderNull();
            var abschnitte = laender ? null : Ligapyramide.Eingaben();
            var pokalsiegerId = laender ? null : Ligapyramide.PokalsiegerId;

            Rangliste? gespeichert;
            if (IstNeuModus)
            {
                var eingabe = new RanglisteErstellenEingabe(Name, datum, Quelle, eintraege,
                    ProfigrenzeSpielklasse: profigrenze, Abschnitte: abschnitte, PokalsiegerId: pokalsiegerId,
                    Art: Art, LandEintraege: landEintraege);
                var neu = await _service.ErstellenAsync(eingabe);
                await LadenAsync();
                gespeichert = Ranglisten.FirstOrDefault(r => r.Id == neu.Id);
            }
            else if (Ausgewaehltes is not null)
            {
                var id = Ausgewaehltes.Id;
                var eingabe = new RanglisteAktualisierenEingabe(
                    Name, datum, Quelle, eintraege, ProfigrenzeSpielklasse: profigrenze,
                    Abschnitte: abschnitte, PokalsiegerId: pokalsiegerId, LandEintraege: landEintraege);
                await _service.AktualisierenAsync(id, eingabe);
                await LadenAsync();
                gespeichert = Ranglisten.FirstOrDefault(r => r.Id == id);
            }
            else
            {
                return;
            }

            // Explizit statt nur über die Ausgewaehltes-Zuweisung: EF Core gibt beim Neuladen
            // innerhalb desselben DbContext-Scopes für bereits getrackte Entitäten dieselbe
            // Instanz zurück (Identity Resolution) — die Zuweisung wäre dann referenzgleich und
            // löste kein PropertyChanged aus, wodurch FormularAusFuellenMit nie liefe.
            Ausgewaehltes = gespeichert;
            FormularAusFuellenMit(gespeichert);
        }
        catch (Exception ex)
        {
            Fehlermeldung = ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(KannAbbrechen))]
    private void Abbrechen() => FormularAusFuellenMit(IstNeuModus ? null : Ausgewaehltes);

    [RelayCommand(CanExecute = nameof(KannLoeschen))]
    private async Task Loeschen()
    {
        if (Ausgewaehltes is null) return;

        var bestaetigt = await _dialogService.BestaetigenAsync(
            "Rangliste löschen", $"Soll '{Ausgewaehltes.Name}' wirklich gelöscht werden?");
        if (!bestaetigt) return;

        using var vorgang = _logger.Vorgang($"Ranglisten: löschen ({Ausgewaehltes.Name})", "Rangliste wird gelöscht …");
        Fehlermeldung = null;
        try
        {
            var id = Ausgewaehltes.Id;
            await _service.LoeschenAsync(id);
            await LadenAsync();
            Ausgewaehltes = null;
        }
        catch (Exception ex)
        {
            Fehlermeldung = ex.Message;
        }
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(RanglistenGefiltert)) OnPropertyChanged(nameof(AnzahlText));
        if (_populiertGerade == 0 && e.PropertyName is not null && _formFelder.Contains(e.PropertyName))
            IsDirty = true;
    }

    private bool KannSpeichern() => FormularAktiv && IsDirty && Ligapyramide.Fehler.Count == 0;
    private bool KannAbbrechen() => FormularAktiv && IsDirty;

    public bool HatUngespeicherteAenderungen => FormularAktiv && IsDirty;
    private bool KannLoeschen() => Ausgewaehltes is not null && !IstNeuModus;
}
