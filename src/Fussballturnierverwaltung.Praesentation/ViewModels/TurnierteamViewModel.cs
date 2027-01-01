using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Microsoft.Extensions.Logging;
using System.ComponentModel;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Reiter „Turnierteam“ von <see cref="TurnierlisteViewModel"/> (#847): wer mit welcher Rolle zum Turnier gehört.
/// Für den App-Administrator und die Turnierleitung des Turniers (#659), bei Vorlagen ohne Inhalt. Änderungen gelten erst mit
/// „Speichern“ (#859).</summary>
public sealed partial class TurnierteamViewModel : ViewModelBase, IRibbonAware, IHatUngespeicherteAenderungen
{
    public const string VORLAGE_HINWEIS = "Vorlagen haben kein Turnierteam.";

    private const string NICHT_DEINES = "Das Turnierteam verwaltet die Turnierleitung dieses Turniers.";

    private readonly IAktuellerBenutzer _benutzer;
    private readonly ILogger<TurnierteamViewModel> _logger;
    private readonly Eingabesperre _sperre;

    public TurnierteamViewModel(IAktuellerBenutzer benutzer, ZuordnungslisteViewModel liste, ILogger<TurnierteamViewModel> logger)
    {
        _benutzer = benutzer;
        _logger = logger;
        _sperre = new(() => OnPropertyChanged(nameof(EingabeFrei)));
        Liste = liste;
        Liste.PropertyChanged += AufListeGeaendert;
    }

    public ZuordnungslisteViewModel Liste { get; }

    /// <summary>Den Reiter bekommt, wer irgendein Team verwaltet.</summary>
    public bool IstAngeboten => _benutzer.Aktuell.DarfIrgendwo(Berechtigung.HelferZuordnen);

    /// <summary>Steht statt der Liste da; <c>null</c>, wenn es ein Team gibt.</summary>
    public string? Hinweis { get; private set => SetProperty(ref field, value); } = "Bitte zuerst ein Turnier auswählen.";

    /// <summary>Das Turnier, dessen Team gerade gezeigt wird.</summary>
    public int? TurnierId { get; private set; }

    /// <summary>Während des Speicherns nimmt der Reiter keine Eingaben an.</summary>
    public bool EingabeFrei => !_sperre.IstGesperrt;

    public bool HatUngespeicherteAenderungen => Liste.HatAenderungen;

    public string RibbonTabTitel => "Turnierteam";
    public ICommand? NeuBefehl => null;
    public ICommand? SpeichernBefehl => SpeichernCommand;
    public ICommand? AbbrechenBefehl => AbbrechenCommand;
    public ICommand? LoeschenBefehl => null;
    public bool HatLoeschenAktion => false;

    /// <summary>Ruft nur, wer den DbContext-Schutz der Seite hält.</summary>
    public async Task InstanzSetzenAsync(TurnierInstanz? instanz)
    {
        Liste.Leeren();
        TurnierId = instanz?.Id;
        if (!IstAngeboten) return;
        Hinweis = instanz switch
        {
            null => "Bitte zuerst ein Turnier auswählen.",
            { Status: TurnierStatus.Vorlage } => VORLAGE_HINWEIS,
            _ when !_benutzer.Aktuell.Darf(Berechtigung.HelferZuordnen, instanz.Id) => NICHT_DEINES,
            _ => null,
        };
        if (Hinweis is null) await Liste.AmTurnierAsync(instanz!.Id);
    }

    [RelayCommand(CanExecute = nameof(HatAenderungen))]
    private Task Speichern() => AusfuehrenAsync("speichern", "Turnierteam wird gespeichert …", Liste.AenderungenSpeichernAsync);

    [RelayCommand(CanExecute = nameof(HatAenderungen))]
    private Task Abbrechen() => AusfuehrenAsync("abbrechen", "Änderungen werden verworfen …", Liste.VerwerfenAsync);

    private bool HatAenderungen() => Liste.HatAenderungen;

    private async Task AusfuehrenAsync(string was, string anzeige, Func<Task> aktion)
    {
        using var sperre = _sperre.Sperren();
        using var schutz = await Liste.DbContextSchutz.BetretenAsync();
        // Inzwischen kann ein anderes Turnier geladen oder schon gespeichert sein
        if (!HatAenderungen()) return;
        using var vorgang = _logger.Vorgang($"Turnierteam: {was} (Instanz {TurnierId})", anzeige);
        try
        {
            await aktion();
        }
        catch (Exception ex)
        {
            Liste.Fehlermeldung = Fehlertext.Fuer(ex);
        }
    }

    private void AufListeGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ZuordnungslisteViewModel.HatAenderungen)) return;
        SpeichernCommand.NotifyCanExecuteChanged();
        AbbrechenCommand.NotifyCanExecuteChanged();
        // Darüber erfährt die Seite, dass sich ihr ungespeicherter Stand geändert hat
        OnPropertyChanged(nameof(SpeichernBefehl));
        OnPropertyChanged(nameof(HatUngespeicherteAenderungen));
    }
}
