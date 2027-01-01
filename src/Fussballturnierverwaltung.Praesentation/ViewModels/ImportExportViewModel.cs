using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.ImportExport;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>
/// #290, 1:1-Port aus Wpf/ViewModels/ImportExportViewModel.cs — letzter Menüpunkt der WinUI3-Migration.
/// WPFs Microsoft.Win32.OpenFileDialog/SaveFileDialog ersetzt durch IDialogService.CsvDateiOeffnenAsync/
/// DateiSpeichernUnterAsync (FileOpenPicker/FileSavePicker brauchen unter WinUI3 Desktop ein Fenster-Handle,
/// das das ViewModel nicht kennt — Precedent: BilddateiWaehlenAsync).
/// </summary>
public partial class ImportExportViewModel : ViewModelBase, IRibbonAware, IHatBereichsbild
{
    private readonly MannschaftenCsvService _service;
    private readonly TurnierExportService   _turnierExport;
    private readonly TurnierInstanzService  _instanzService;
    private readonly IAktuellerBenutzer     _benutzer;
    private readonly IDialogService         _dialogService;

    // ── Turnier für Export ────────────────────────────────────────────────────

    [ObservableProperty] private ObservableCollection<TurnierInstanz> _instanzen = [];
    [ObservableProperty] private TurnierInstanz? _ausgewaehlteInstanz;

    // ── Status ────────────────────────────────────────────────────────────────

    [ObservableProperty] private bool    _istLadend;
    [ObservableProperty] private string? _fehlermeldung;
    [ObservableProperty] private string? _statusMeldung;
    [ObservableProperty] private string? _importDetail;

    // ── Zusatz-Befehle (Panel-Buttons) ────────────────────────────────────────

    public AsyncRelayCommand SpielplanExportierenBefehl   { get; }
    public AsyncRelayCommand TurnierJsonExportierenBefehl { get; }

    // ── IRibbonAware ──────────────────────────────────────────────────────────

    // Ribbon-Standardaktionen (Neu/Speichern/Abbrechen) bewusst komplett ausgeblendet: die Seite hat für
    // Import/Mannschaften-Export/Spielplan-Export/Turnier-Export bereits eigene Buttons im Formular selbst,
    // ein Ribbon-Duplikat ist überflüssig (Nutzer-Feedback #290-Nachzug).
    public string    RibbonTabTitel  => "Import / Export";
    public string?   Bereichsbild    => "bereich-importexport";
    public ICommand   NeuBefehl       => _neuBefehl;
    public ICommand   SpeichernBefehl => _speichernBefehl;
    public ICommand?  AbbrechenBefehl => null;
    public ICommand?  LoeschenBefehl  => null;
    public bool       HatStandardAktionen => false;
    public bool       HatLoeschenAktion   => false;

    /// <summary>Mannschaften ein- und ausspielen gehört zu den Stammdaten (#659).</summary>
    public bool DarfStammdaten => _benutzer.Aktuell.DarfIrgendwo(Berechtigung.StammdatenVerwalten);

    private readonly AsyncRelayCommand _neuBefehl;
    private readonly AsyncRelayCommand _speichernBefehl;

    // ── Konstruktor ───────────────────────────────────────────────────────────

    public ImportExportViewModel(
        MannschaftenCsvService service, TurnierExportService turnierExport, TurnierInstanzService instanzService,
        IDialogService dialogService, IAktuellerBenutzer benutzer)
    {
        _service        = service;
        _turnierExport  = turnierExport;
        _instanzService = instanzService;
        _dialogService  = dialogService;
        _benutzer       = benutzer;

        _neuBefehl       = new AsyncRelayCommand(MannschaftenImportierenAsync, () => !IstLadend);
        _speichernBefehl = new AsyncRelayCommand(MannschaftenExportierenAsync,  () => !IstLadend);

        SpielplanExportierenBefehl   = new AsyncRelayCommand(SpielplanExportierenAsync,   () => AusgewaehlteInstanz != null && !IstLadend);
        TurnierJsonExportierenBefehl = new AsyncRelayCommand(TurnierJsonExportierenAsync,  () => AusgewaehlteInstanz != null && !IstLadend);
    }

    // ── Initialisierung ───────────────────────────────────────────────────────

    public override async Task AktivierenAsync()
    {
        // Nur tatsächliche Turniere zum Export anbieten, keine Turniervorlagen (TurnierStatus.Vorlage) —
        // AlleAbrufenAsync liefert seit der Vorlage/Instanz-Vereinheitlichung (#294/#297) beide in derselben
        // Tabelle zurück.
        var liste = await _instanzService.AlleAbrufenAsync();
        Instanzen.Clear();
        foreach (var i in liste.Where(i => i.Status != TurnierStatus.Vorlage
            && _benutzer.Aktuell.Darf(Berechtigung.TurniereExportieren, i.Id)))
            Instanzen.Add(i);
    }

    protected override IReadOnlyList<IAsyncRelayCommand> BefehleMitDatenbankzugriff =>
        [_neuBefehl, _speichernBefehl, SpielplanExportierenBefehl, TurnierJsonExportierenBefehl];

    // ── Property-Reaktionen ───────────────────────────────────────────────────

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (e.PropertyName is nameof(AusgewaehlteInstanz) or nameof(IstLadend))
        {
            SpielplanExportierenBefehl.NotifyCanExecuteChanged();
            TurnierJsonExportierenBefehl.NotifyCanExecuteChanged();
            _neuBefehl.NotifyCanExecuteChanged();
            _speichernBefehl.NotifyCanExecuteChanged();
        }
    }

    // ── Import ────────────────────────────────────────────────────────────────

    private async Task MannschaftenImportierenAsync()
    {
        var quelle = await _dialogService.CsvDateiOeffnenAsync();
        if (quelle is null) return;

        ResetStatus();
        IstLadend = true;
        try
        {
            await using var inhalt = quelle.Oeffnen();
            var ergebnis = await _service.MannschaftenImportierenAsync(inhalt);

            if (ergebnis.Neu > 0 || ergebnis.Aktualisiert > 0)
            {
                var teile = new List<string>();
                if (ergebnis.Neu          > 0) teile.Add($"{ergebnis.Neu} neu");
                if (ergebnis.Aktualisiert > 0) teile.Add($"{ergebnis.Aktualisiert} aktualisiert");
                StatusMeldung = $"Mannschaft(en) importiert: {string.Join(", ", teile)}.";
            }

            if (ergebnis.Fehler > 0)
            {
                var details = string.Join("\n", ergebnis.FehlerMeldungen.Take(10));
                var rest    = ergebnis.FehlerMeldungen.Count > 10
                    ? $"\n… und {ergebnis.FehlerMeldungen.Count - 10} weitere."
                    : "";
                ImportDetail  = details + rest;
                Fehlermeldung = $"{ergebnis.Fehler} Zeile(n) mit Fehlern.";
            }
        }
        catch (Exception ex)
        {
            Fehlermeldung = Fehlertext.Fuer(ex);
        }
        finally
        {
            IstLadend = false;
        }
    }

    // ── Export ────────────────────────────────────────────────────────────────

    private Task MannschaftenExportierenAsync() => ExportierenAsync(
        "Mannschaften.csv", "csv", "CSV-Datei",
        async inhalt => $"{await _service.MannschaftenExportierenCsvAsync(inhalt)} Mannschaft(en) exportiert");

    private async Task SpielplanExportierenAsync()
    {
        if (AusgewaehlteInstanz is not { } instanz) return;

        await ExportierenAsync(
            Sicher($"Spielplan_{instanz.Name}_{instanz.SaisonOderJahr}.csv"), "csv", "CSV-Datei",
            async inhalt => $"{await _turnierExport.SpielplanExportierenCsvAsync(instanz.Id, inhalt)} Spiel(e) exportiert");
    }

    private async Task TurnierJsonExportierenAsync()
    {
        if (AusgewaehlteInstanz is not { } instanz) return;

        await ExportierenAsync(
            Sicher($"Turnier_{instanz.Name}_{instanz.SaisonOderJahr}.json"), "json", "JSON-Datei",
            async inhalt =>
            {
                await _turnierExport.TurnierExportierenJsonAsync(instanz.Id, inhalt);
                return "Turnierdaten exportiert";
            });
    }

    /// <summary>Der gemeinsame Ablauf der drei Exporte. Der Inhalt entsteht erst vollständig im Speicher: Scheitert der
    /// Export, bleibt eine vorhandene Zieldatei unberührt (#807).</summary>
    /// <param name="erzeugen">Schreibt den Inhalt und liefert den Anfang der Statusmeldung.</param>
    private async Task ExportierenAsync(
        string vorschlag, string erweiterung, string dateiTyp, Func<Stream, Task<string>> erzeugen)
    {
        var ziel = await _dialogService.DateiSpeichernUnterAsync(vorschlag, erweiterung, dateiTyp);
        if (ziel is null) return;

        ResetStatus();
        IstLadend = true;
        try
        {
            using var puffer = new MemoryStream();
            var meldung = await erzeugen(puffer);
            puffer.Position = 0;
            await ziel.SchreibenAsync(puffer);
            StatusMeldung = $"{meldung} → {ziel.Bezeichnung}";
        }
        catch (Exception ex)
        {
            Fehlermeldung = Fehlertext.Fuer(ex);
        }
        finally
        {
            IstLadend = false;
        }
    }

    // ── Hilfsmethoden ─────────────────────────────────────────────────────────

    private void ResetStatus()
    {
        Fehlermeldung = null;
        StatusMeldung = null;
        ImportDetail  = null;
    }

    // Feste Liste statt Path.GetInvalidFileNameChars(): auf einem Linux-Host blieben sonst „:“ oder „?“ stehen (#807)
    private const string UNZULAESSIG = "<>:\"/\\|?*";

    private static string Sicher(string name)
        => string.Concat(name.Select(c => char.IsControl(c) || UNZULAESSIG.Contains(c) ? '_' : c));
}
