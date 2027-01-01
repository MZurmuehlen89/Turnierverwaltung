using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Stammdaten.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

public record KontinentOption(string Anzeige, Kontinent? Wert);

/// <summary>Reiter „Länder“ der Seite Länder &amp; Verbände (#606).</summary>
public partial class LandEditorViewModel : ObservableObject
{
    private readonly LandService _landService;
    private readonly LandValidator _landValidator;
    private readonly IDialogService _dialogService;
    private readonly ILogger<LandEditorViewModel> _logger;
    private Func<Task>? _neuLaden;
    private readonly AuswahlWechsel<Land> _wechsel;
    private int _populiertGerade;

    private static readonly VerbandFilterOption AllesVerband = new("— Alle —", null);
    private static readonly KontinentOption AllesKontinent = new("— Alle —", null);
    private static readonly IReadOnlyList<KontinentOption> _kontinentFormularOptionen =
        Enum.GetValues<Kontinent>()
            .Select(k => new KontinentOption(KontinentAnzeigeName(k), k))
            .ToList();

    [ObservableProperty] private string? _fehlermeldung;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LaenderGefiltert))]
    private ObservableCollection<Land> _laender = [];

    [ObservableProperty] private IReadOnlyList<Verband> _verbaende = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LaenderGefiltert))]
    private string _suchbegriff = "";

    // Nullable, obwohl fachlich nie "leer": Bindet eine WinUI-ComboBox TwoWay an diese Property, setzt sie
    // SelectedItem auf null, sobald der gewählte Eintrag aus den Optionen verschwindet — die On...Changed-Hooks
    // unten fangen das ab und stellen sofort die "Alle"-Sentinel wieder her (Fund aus #281-Test).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LaenderGefiltert))]
    private VerbandFilterOption? _filterVerbandOption = AllesVerband;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LaenderGefiltert))]
    private KontinentOption? _filterKontinentOption = AllesKontinent;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoeschenCommand))]
    private Land? _ausgewaehltesLand;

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
    private bool _istNeuModus;

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _kurzname = "";
    [ObservableProperty] private string _fifaCode = "";
    [ObservableProperty] private KontinentOption _kontinentAuswahl = _kontinentFormularOptionen[0];
    [ObservableProperty] private Verband? _verband;
    [ObservableProperty] private byte[]? _flaggeDaten;
    [ObservableProperty] private RanglistenOption? _rangliste = RanglistenOption.Keine;

    /// <summary>Live-Prüfung des Länderformulars (#602); sperrt Speichern, solange sie Fehler enthält.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SpeichernCommand))]
    private IReadOnlyList<Feldfehler> _fehler = [];

    // Ranglisten zur Auswahl (#572), „keine“ zuerst.
    [ObservableProperty] private IReadOnlyList<RanglistenOption> _ranglistenOptionen = [RanglistenOption.Keine];

    // ── Berechnete Listen ─────────────────────────────────────────────────────
    public IEnumerable<Land> LaenderGefiltert => Laender
        .Where(l => string.IsNullOrWhiteSpace(Suchbegriff)
            || l.Name.Contains(Suchbegriff, StringComparison.OrdinalIgnoreCase)
            || l.Kurzname.Contains(Suchbegriff, StringComparison.OrdinalIgnoreCase)
            || l.FifaCode.Contains(Suchbegriff, StringComparison.OrdinalIgnoreCase))
        .Where(l => FilterVerbandOption?.Wert == null || l.VerbandId == FilterVerbandOption.Wert.Id)
        .Where(l => FilterKontinentOption?.Wert == null || l.Kontinent == FilterKontinentOption.Wert);

    // Wird in OnPropertyChanged mit LaenderGefiltert nachgezogen (alle Quellen automatisch).
    public string AnzahlText => DatensatzAnzahl.Text(
        LaenderGefiltert.Count(), Laender.Count,
        !string.IsNullOrWhiteSpace(Suchbegriff) || FilterVerbandOption?.Wert != null
            || FilterKontinentOption?.Wert != null,
        "Land", "Länder");

    // #838: Die Liste bleibt dieselbe und wird nur angeglichen – eine neu zugewiesene nimmt der ComboBox die Anzeige.
    public ObservableCollection<VerbandFilterOption> VerbandFilterOptionen { get; } = [AllesVerband];

    public IReadOnlyList<KontinentOption> KontinentFilterOptionen =>
        [AllesKontinent, .. _kontinentFormularOptionen];

    public IReadOnlyList<KontinentOption> KontinentFormularOptionen => _kontinentFormularOptionen;

    private static string KontinentAnzeigeName(Kontinent k) => k switch
    {
        Kontinent.Europa               => "Europa",
        Kontinent.Suedamerika          => "Südamerika",
        Kontinent.NordUndMittelamerika => "Nord- & Mittelamerika",
        Kontinent.Afrika               => "Afrika",
        Kontinent.Asien                => "Asien",
        Kontinent.Ozeanien             => "Ozeanien",
        _                              => k.ToString()
    };

    private static readonly HashSet<string> _formFelder =
    [
        nameof(Name), nameof(Kurzname), nameof(FifaCode),
        nameof(KontinentAuswahl), nameof(Verband), nameof(FlaggeDaten), nameof(Rangliste)
    ];

    /// <summary>Wer den gezeigten Datensatz wann angelegt und geändert hat (#660).</summary>
    public ProtokollViewModel Protokoll { get; }

    public LandEditorViewModel(
        LandService landService, LandValidator landValidator, IDialogService dialogService,
        ILogger<LandEditorViewModel> logger, ProtokollViewModel protokoll)
    {
        Protokoll = protokoll;
        _landService = landService;
        _landValidator = landValidator;
        _dialogService = dialogService;
        _logger = logger;
        _wechsel = new(dialogService, () => HatUngespeicherteAenderungen, SpeichernCommand,
            l => AusgewaehltesLand = l, id => Laender.FirstOrDefault(l => l.Id == id), FormularAusFuellenMit);
    }

    /// <summary>Lädt nach dem Speichern oder Löschen die ganze Seite neu – Länder zeigen den Verband.</summary>
    public void NeuLadenUeber(Func<Task> neuLaden) => _neuLaden = neuLaden;

    // Ohne Rahmen bliebe die Liste nach dem Speichern still veraltet – darum laut scheitern statt nichts tun.
    private Task NeuLadenAsync() =>
        (_neuLaden ?? throw new InvalidOperationException("Neuladen nicht festgelegt (NeuLadenUeber).")).Invoke();

    public async Task LadenAsync(IReadOnlyList<Verband> verbaende, IReadOnlyList<RanglistenOption> ranglistenOptionen)
    {
        await Protokoll.NamenLadenAsync();
        var laender = await _landService.AlleAbrufenMitVerbandAsync();
        var (verbandId, ranglisteId) = (Verband?.Id, Rangliste?.Id);
        // Die ComboBoxen schreiben beim Ersetzen ihrer Einträge null zurück – das ist keine Änderung (#812)
        _populiertGerade++;
        try
        {
            RanglistenOptionen = ranglistenOptionen;
            Laender = new ObservableCollection<Land>(laender.OrderBy(l => l.Name));
            Verbaende = verbaende;
            VerbandFilterOptionenAngleichen();
            // Speichern im anderen Reiter füllt ein offenes Formular nicht neu: seine Wahl wiederherstellen
            if (FormularAktiv)
            {
                Verband = Verbaende.FirstOrDefault(v => v.Id == verbandId);
                Rangliste = RanglistenOption.Fuer(RanglistenOptionen, ranglisteId);
            }
        }
        finally
        {
            _populiertGerade--;
        }
        AktualisiereFehler();
    }

    private void VerbandFilterOptionenAngleichen()
    {
        var verbandId = FilterVerbandOption?.Wert?.Id;
        SammlungsAbgleich.OptionenAbgleichen(VerbandFilterOptionen,
            [AllesVerband, .. Verbaende.Select(v => new VerbandFilterOption(v.Name, v))],
            VerbandFilterOption.Gleich);
        FilterVerbandOption = VerbandFilterOptionen.FirstOrDefault(o => o.Wert?.Id == verbandId) ?? AllesVerband;
        OnPropertyChanged(nameof(VerbandFilterOptionen));
    }

    public void MeldungVerwerfen() => Fehlermeldung = null;

    public bool HatUngespeicherteAenderungen => FormularAktiv && IsDirty;

    // Null-Guards: siehe Kommentar an _filterVerbandOption (WinUI-ComboBox-ItemsSource-Reset).
    partial void OnFilterVerbandOptionChanged(VerbandFilterOption? value)
    {
        if (value is null) FilterVerbandOption = AllesVerband;
    }

    partial void OnFilterKontinentOptionChanged(KontinentOption? value)
    {
        if (value is null) FilterKontinentOption = AllesKontinent;
    }

    partial void OnAusgewaehltesLandChanged(Land? value) => _wechsel.Gewaehlt(value);

    private void FormularAusFuellenMit(Land? land)
    {
        _wechsel.Merken(land);
        Protokoll.Zeigen(land);
        _populiertGerade++;
        try
        {
            if (land is null)
            {
                FormularAktiv = false;
                IstNeuModus = false;
                Name = Kurzname = FifaCode = "";
                KontinentAuswahl = _kontinentFormularOptionen[0];
                Verband = null;
                FlaggeDaten = null;
                Rangliste = RanglistenOption.Keine;
            }
            else
            {
                FormularAktiv = true;
                IstNeuModus = false;
                Name = land.Name;
                Kurzname = land.Kurzname;
                FifaCode = land.FifaCode;
                KontinentAuswahl = _kontinentFormularOptionen
                    .FirstOrDefault(k => k.Wert == land.Kontinent) ?? _kontinentFormularOptionen[0];
                Verband = Verbaende.FirstOrDefault(v => v.Id == land.VerbandId);
                FlaggeDaten = land.Flagge;
                Rangliste = RanglistenOption.Fuer(RanglistenOptionen, land.RanglisteId);
            }
            IsDirty = false;
            Fehlermeldung = null;
        }
        finally
        {
            _populiertGerade--;
        }
        AktualisiereFehler();
    }

    // ── Ribbon-Befehle ────────────────────────────────────────────────────────

    [RelayCommand]
    private async Task Neu()
    {
        if (!await _wechsel.KlaerenAsync()) return;
        using (_wechsel.Stumm()) AusgewaehltesLand = null;
        _wechsel.Merken(null);
        _populiertGerade++;
        try
        {
            FormularAktiv = true;
            IstNeuModus = true;
            Protokoll.Zeigen(null);
            Name = Kurzname = FifaCode = "";
            KontinentAuswahl = _kontinentFormularOptionen[0];
            Verband = Verbaende.FirstOrDefault();
            FlaggeDaten = null;
            Rangliste = RanglistenOption.Keine;
            Fehlermeldung = null;
        }
        finally
        {
            _populiertGerade--;
        }
        IsDirty = true;
        AktualisiereFehler();
    }

    [RelayCommand]
    private async Task FlaggeWaehlenAsync()
    {
        var daten = await _dialogService.BilddateiWaehlenAsync();
        if (daten is not null) FlaggeDaten = daten;
    }

    [RelayCommand]
    private void FlaggeEntfernen() => FlaggeDaten = null;

    [RelayCommand(CanExecute = nameof(KannSpeichern))]
    private async Task Speichern()
    {
        // Als Vorgang, weil die Seite danach neu lädt: Ladeanzeige und „Bereit“ für GUI-Tests folgen nur offenen
        // Vorgängen (#597, Muster aus #535)
        using var vorgang = _logger.Vorgang($"Länder: speichern ({Name})", "Land wird gespeichert …");
        Fehlermeldung = null;
        try
        {
            // Gezeigt statt AusgewaehltesLand: Die Suche kann den Eintrag aus der Liste genommen haben (#812)
            var id = _wechsel.Gezeigt?.Id ?? 0;
            if (IstNeuModus)
                id = (await _landService.ErstellenAsync(ErstellenEingabe())).Id;
            else
                await _landService.AktualisierenAsync(id, AktualisierenEingabe());
            await NeuLadenAsync();
            var gespeichert = Laender.FirstOrDefault(l => l.Id == id);
            using (_wechsel.Stumm()) AusgewaehltesLand = gespeichert;
            // Ausdrücklich: Bleibt es dieselbe Instanz (EF, ohne ListView im Web), füllt die Auswahl nicht neu (#818)
            FormularAusFuellenMit(gespeichert);
        }
        catch (Exception ex)
        {
            Fehlermeldung = Fehlertext.Fuer(ex);
        }
    }

    [RelayCommand(CanExecute = nameof(KannAbbrechen))]
    private void Abbrechen() => FormularAusFuellenMit(_wechsel.Aktuell);

    [RelayCommand(CanExecute = nameof(KannLoeschen))]
    private async Task Loeschen()
    {
        if (AusgewaehltesLand is null) return;
        // Hängt noch etwas am Land, gleich den Grund zeigen statt erst nachzufragen (#559)
        Fehlermeldung = await LoeschPruefung.SperreErmittelnAsync(_logger, "Länder", () => _landService.LoeschSperreAsync(AusgewaehltesLand.Id));
        if (Fehlermeldung is not null) return;
        var bestaetigt = await _dialogService.BestaetigenAsync(
            "Land löschen", $"Soll '{AusgewaehltesLand.Name}' wirklich gelöscht werden?");
        if (!bestaetigt) return;
        using var vorgang = _logger.Vorgang($"Länder: löschen ({AusgewaehltesLand.Name})", "Land wird gelöscht …");
        Fehlermeldung = null;
        try
        {
            await _landService.LoeschenAsync(AusgewaehltesLand.Id);
            await NeuLadenAsync();
            using (_wechsel.Stumm()) AusgewaehltesLand = null;
            FormularAusFuellenMit(null);
        }
        catch (Exception ex)
        {
            Fehlermeldung = Fehlertext.Fuer(ex);
        }
    }

    [RelayCommand]
    private void FilterZuruecksetzen()
    {
        Suchbegriff = "";
        FilterVerbandOption = AllesVerband;
        FilterKontinentOption = AllesKontinent;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(LaenderGefiltert)) OnPropertyChanged(nameof(AnzahlText));
        if (_populiertGerade != 0) return;
        if (_formFelder.Contains(e.PropertyName!))
        {
            IsDirty = true;
            AktualisiereFehler();
        }
    }

    // ── Live-Prüfung (#602) ───────────────────────────────────────────────────

    private LandErstellenEingabe ErstellenEingabe() => new(
        Name, Kurzname, FifaCode, KontinentAuswahl.Wert ?? Kontinent.Europa,
        Verband?.Id ?? 0, FlaggeDaten, Rangliste?.Id);

    private LandAktualisierenEingabe AktualisierenEingabe() => new(
        Name, Kurzname, FifaCode, KontinentAuswahl.Wert ?? Kontinent.Europa,
        Verband?.Id ?? 0, FlaggeDaten, Rangliste?.Id);

    // Erstellen und Bearbeiten prüfen dieselben Regeln – die Live-Prüfung nimmt darum immer die Erstellen-Eingabe.
    private void AktualisiereFehler() =>
        Fehler = FormularAktiv ? _landValidator.Validieren(ErstellenEingabe()).Meldungen : [];

    private bool KannSpeichern() => FormularAktiv && IsDirty && Fehler.Count == 0;

    private bool KannAbbrechen() => FormularAktiv && IsDirty;

    private bool KannLoeschen() => AusgewaehltesLand is not null && !IstNeuModus;
}
