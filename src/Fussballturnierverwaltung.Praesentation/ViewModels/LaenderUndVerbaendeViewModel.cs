using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Seite mit den Reitern Länder und Verbände; jeder Reiter ist ein eigener Editor (#606).</summary>
public partial class LaenderUndVerbaendeViewModel : ViewModelBase, IRibbonAware, IHatUngespeicherteAenderungen, IVerlassenBestaetigen,
    IHatBereichsbild
{
    private const int LAENDER_REITER = 0;
    private const int VERBAENDE_REITER = 1;

    private readonly RanglisteService _ranglisteService;
    private readonly IDialogService _dialogService;
    private bool _klaerungLaeuft;

    public LandEditorViewModel LandEditor { get; }
    public VerbandEditorViewModel VerbandEditor { get; }

    // ── Aktiver Tab ───────────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NeuBefehl))]
    [NotifyPropertyChangedFor(nameof(SpeichernBefehl))]
    [NotifyPropertyChangedFor(nameof(AbbrechenBefehl))]
    [NotifyPropertyChangedFor(nameof(LoeschenBefehl))]
    [NotifyPropertyChangedFor(nameof(Bereichsbild))]
    private int _aktiverTabIndex;

    [ObservableProperty] private bool _istLadend;

    // ── IRibbonAware ──────────────────────────────────────────────────────────
    public string RibbonTabTitel => "Länder & Verbände";
    public string? Bereichsbild => AktiverTabIndex == 0 ? "bereich-laender" : "bereich-verbaende";
    public ICommand? NeuBefehl => AktiverTabIndex == 0 ? LandEditor.NeuCommand : VerbandEditor.NeuCommand;
    public ICommand? SpeichernBefehl => AktiverTabIndex == 0 ? LandEditor.SpeichernCommand : VerbandEditor.SpeichernCommand;
    public ICommand? AbbrechenBefehl => AktiverTabIndex == 0 ? LandEditor.AbbrechenCommand : VerbandEditor.AbbrechenCommand;
    public ICommand? LoeschenBefehl => AktiverTabIndex == 0 ? LandEditor.LoeschenCommand : VerbandEditor.LoeschenCommand;

    public LaenderUndVerbaendeViewModel(
        LandEditorViewModel landEditor, VerbandEditorViewModel verbandEditor, RanglisteService ranglisteService,
        IDialogService dialogService)
    {
        LandEditor = landEditor;
        VerbandEditor = verbandEditor;
        _ranglisteService = ranglisteService;
        _dialogService = dialogService;
        LandEditor.NeuLadenUeber(LadenAsync);
        VerbandEditor.NeuLadenUeber(LadenAsync);
    }

    public override async Task AktivierenAsync() => await LadenAsync();

    private async Task LadenAsync()
    {
        IstLadend = true;
        try
        {
            var ranglisten = await _ranglisteService.MannschaftsRanglistenOhneEintraegeAbrufenAsync();
            IReadOnlyList<RanglistenOption> ranglistenOptionen =
                [RanglistenOption.Keine, .. ranglisten.OrderBy(r => r.Name).Select(r => new RanglistenOption(r.Name, r.Id))];

            await VerbandEditor.LadenAsync(ranglistenOptionen);
            await LandEditor.LadenAsync(VerbandEditor.Verbaende, ranglistenOptionen);
        }
        finally
        {
            IstLadend = false;
        }
    }

    // Beide Reiter zeigten früher dieselbe Fehlermeldung – sie gehört zum Reiter, in dem sie entstand (#559)
    partial void OnAktiverTabIndexChanged(int value)
    {
        LandEditor.MeldungVerwerfen();
        VerbandEditor.MeldungVerwerfen();
    }

    // Unabhaengig vom aktiven Tab: auch das inaktive Formular wuerde bei Navigation verloren gehen.
    public bool HatUngespeicherteAenderungen =>
        LandEditor.HatUngespeicherteAenderungen || VerbandEditor.HatUngespeicherteAenderungen;

    // ── Verlassen der Seite (#833) ────────────────────────────────────────────
    // Der Speichern-Befehl des Ribbons gilt nur dem aktiven Reiter: Die Seite fragt darum selbst, für beide.
    public async Task<bool> VerlassenBestaetigenAsync()
    {
        // Ein zweiter Menüklick während der Klärung bleibt ohne Wirkung: Er könnte sonst mitten im Speichern verwerfen.
        if (_klaerungLaeuft) return false;
        if (!HatUngespeicherteAenderungen) return true;

        _klaerungLaeuft = true;
        try
        {
            return await FragenUndErledigenAsync();
        }
        finally { _klaerungLaeuft = false; }
    }

    private async Task<bool> FragenUndErledigenAsync() =>
        await _dialogService.UngespeicherteAenderungenAbfragenAsync(OffenerBereich()) switch
        {
            UngespeichertAntwort.Speichern => await AlleSpeichernAsync(),
            UngespeichertAntwort.Verwerfen => AlleVerwerfen(),
            _ => false,
        };

    private string OffenerBereich() =>
        (LandEditor.HatUngespeicherteAenderungen, VerbandEditor.HatUngespeicherteAenderungen) switch
        {
            (true, true) => "in den Reitern „Länder“ und „Verbände“",
            (true, false) => "im Reiter „Länder“",
            _ => "im Reiter „Verbände“",
        };

    // Verbände zuerst: Die Länder zeigen sie.
    private async Task<bool> AlleSpeichernAsync() =>
        (!VerbandEditor.HatUngespeicherteAenderungen
            || await SpeichernAsync(VERBAENDE_REITER, VerbandEditor.SpeichernCommand, () => VerbandEditor.HatUngespeicherteAenderungen))
        && (!LandEditor.HatUngespeicherteAenderungen
            || await SpeichernAsync(LAENDER_REITER, LandEditor.SpeichernCommand, () => LandEditor.HatUngespeicherteAenderungen));

    // Den Reiter vor dem Speichern zeigen: Scheitert es, steht man dort, und der Wechsel verwirft die Meldung nicht.
    private async Task<bool> SpeichernAsync(int reiter, IAsyncRelayCommand speichern, Func<bool> nochOffen)
    {
        AktiverTabIndex = reiter;
        if (speichern.CanExecute(null)) await speichern.ExecuteAsync(null);
        return !nochOffen();
    }

    private bool AlleVerwerfen()
    {
        if (LandEditor.HatUngespeicherteAenderungen) LandEditor.AbbrechenCommand.Execute(null);
        if (VerbandEditor.HatUngespeicherteAenderungen) VerbandEditor.AbbrechenCommand.Execute(null);
        return true;
    }
}
