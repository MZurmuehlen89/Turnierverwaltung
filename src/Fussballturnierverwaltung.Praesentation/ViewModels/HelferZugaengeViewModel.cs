using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Zugaenge;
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

/// <summary>Übergang bis zur Seite „Benutzer“ (#847 Schritt 5): die Seite aus #658 auf den Diensten der Benutzer. Sie
/// zeigt das Team eines Turniers und Benutzer ohne Turnier, „Neu“ legt einen Zuschauer an.
/// <para>Seite „Helfer-Zugänge“ (#658): je Turnier anlegen, umbenennen, QR-Code und PIN zeigen, sperren, neuen Code
/// erzeugen und löschen. Nur für den Administrator; das Menü bietet sie Helfern nicht an, der Dienst weist sie ab.</para></summary>
public partial class HelferZugaengeViewModel
    : ViewModelBase, IRibbonAware, IHatUngespeicherteAenderungen, IHatBereichsbild
{
    private readonly BenutzerkontoService _service;
    private readonly TurnierzuordnungService _zuordnungen;
    private readonly TurnierInstanzService _turnierService;
    private readonly AusgewaehlteTurnierInstanzService _turnierAuswahl;
    private readonly IDialogService _dialog;
    private readonly ILogger<HelferZugaengeViewModel> _logger;
    private readonly AuswahlWechsel<HelferZugangZeile> _wechsel;
    private bool _turnierStumm;
    // Schnelles Weiterblättern in der Turnierauswahl startet sonst zwei Abfragen auf demselben DbContext
    private readonly DbContextReentrancySchutz _schutz = new();
    /// <summary>Das Turnier, zu dem das Formular gehört: Beim Turnierwechsel mit „Speichern“ ist schon das neue gewählt.</summary>
    private int _formularTurnierId;

    [ObservableProperty] private ObservableCollection<TurnierInstanz> _turniere = [];
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NeuCommand))]
    private TurnierInstanz? _gewaehltesTurnier;
    [ObservableProperty] private ObservableCollection<HelferZugangZeile> _zugaenge = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoeschenCommand))]
    [NotifyCanExecuteChangedFor(nameof(SperreUmschaltenCommand))]
    [NotifyCanExecuteChangedFor(nameof(NeuerCodeCommand))]
    [NotifyCanExecuteChangedFor(nameof(CodeZeigenCommand))]
    private HelferZugangZeile? _ausgewaehlt;

    [ObservableProperty] private bool _istLadend;
    [ObservableProperty] private string? _fehlermeldung;

#pragma warning disable S107 // Die Seite verbindet Turnierauswahl, Verwaltung, Formular und Codeanzeige; die letzten zwei sind schon Kind-ViewModels
    public HelferZugaengeViewModel(
        BenutzerkontoService service, TurnierzuordnungService zuordnungen, TurnierInstanzService turnierService,
        AusgewaehlteTurnierInstanzService turnierAuswahl, IDialogService dialog,
        ZugangFormularViewModel formular, ZugangCodeViewModel code, ILogger<HelferZugaengeViewModel> logger)
#pragma warning restore S107
    {
        _service = service;
        _zuordnungen = zuordnungen;
        _turnierService = turnierService;
        _turnierAuswahl = turnierAuswahl;
        _dialog = dialog;
        _logger = logger;
        Formular = formular;
        Code = code;
        _wechsel = new(dialog, () => HatUngespeicherteAenderungen, SpeichernCommand,
            z => Ausgewaehlt = z, id => Zugaenge.FirstOrDefault(z => z.Id == id), FormularFuellen);
        Formular.PropertyChanged += AufFormularGeaendert;
    }

    public ZugangFormularViewModel Formular { get; }
    public ZugangCodeViewModel Code { get; }

    public bool HatKeinTurnier => Turniere.Count == 0;
    public bool HatKeinenZugang => Zugaenge.Count == 0;

    // ── IRibbonAware ──────────────────────────────────────────────────────────
    public string RibbonTabTitel => "Helfer-Zugänge";
    public string? Bereichsbild => "bereich-wartung";
    public ICommand? NeuBefehl => NeuCommand;
    public ICommand? SpeichernBefehl => SpeichernCommand;
    public ICommand? AbbrechenBefehl => AbbrechenCommand;
    public ICommand? LoeschenBefehl => LoeschenCommand;
    public IReadOnlyList<RibbonGruppe> RibbonZusatzGruppen =>
    [
        new RibbonGruppe
        {
            Header = "Zugang",
            Aktionen =
            [
                new RibbonAktion
                {
                    Header = Ausgewaehlt?.Zustand == BenutzerZustand.Deaktiviert ? "Entsperren" : "Sperren",
                    AutomationId = "Befehlsleiste.ZugangSperren",
                    Befehl = SperreUmschaltenCommand,
                    Symbol = Symbol.Abbrechen,
                },
                new RibbonAktion
                {
                    Header = "Neuer Code",
                    AutomationId = "Befehlsleiste.ZugangNeuerCode",
                    Befehl = NeuerCodeCommand,
                    Symbol = Symbol.Erneuern,
                },
            ],
        },
    ];

    public bool HatUngespeicherteAenderungen => Formular is { Aktiv: true, IsDirty: true };

    public override async Task AktivierenAsync()
    {
        IstLadend = true;
        try
        {
            Turniere = new(await _turnierService.AlleAbrufenAsync());
            OnPropertyChanged(nameof(HatKeinTurnier));
            TurnierZeigen(Turniere.FirstOrDefault(t => t.Id == _turnierAuswahl.TurnierInstanzId)
                ?? Turniere.FirstOrDefault());
            using (await _schutz.BetretenAsync())
                await ZugaengeLadenAsync(GewaehltesTurnier?.Id);
        }
        finally
        {
            IstLadend = false;
        }
    }

    partial void OnGewaehltesTurnierChanged(TurnierInstanz? oldValue, TurnierInstanz? newValue)
    {
        if (_turnierStumm) return;
        if (newValue is not null)
            _ = TurnierWechselnAsync(oldValue, newValue);
        // Die ComboBox leert ihre Auswahl beim Laden der Seite (WinUI-Fallstrick): das Turnier bleibt gewählt
        else if (oldValue is not null)
            OberflaechenTakt.Einreihen(() => TurnierZeigen(oldValue));
    }

    private void TurnierZeigen(TurnierInstanz? turnier)
    {
        _turnierStumm = true;
        GewaehltesTurnier = turnier;
        _turnierStumm = false;
    }

    private async Task TurnierWechselnAsync(TurnierInstanz? alt, TurnierInstanz neu)
    {
        if (!await _wechsel.KlaerenAsync())
        {
            TurnierZeigen(alt);
            return;
        }

        using var vorgang = _logger.Vorgang("Helfer-Zugänge: Turnier wechseln");
        _turnierAuswahl.TurnierInstanzId = neu.Id;
        Fehlermeldung = null;
        await _schutz.AusfuehrenAsync(async () =>
        {
            await ZugaengeLadenAsync(neu.Id);
            AuswahlSetzen(null);
        }, ex => Fehlermeldung = ex.Message, () => GewaehltesTurnier?.Id == neu.Id);
    }

    private async Task ZugaengeLadenAsync(int? turnierId)
    {
        List<HelferZugangZeile> zeilen = [];
        foreach (var konto in await _service.AlleAbrufenAsync())
            if (await GehoertAufDieSeiteAsync(konto.Id, turnierId))
                zeilen.Add(Zeile(konto));
        Zugaenge = new(zeilen);
        OnPropertyChanged(nameof(HatKeinenZugang));
    }

    /// <summary>Das Team des Turniers und wer keines (mehr) hat: Mit seinem Turnier verschwindet nur die Zuordnung, die
    /// Anmeldung gilt weiter. Hier fehlend ließe sie sich nicht mehr sperren.</summary>
    private async Task<bool> GehoertAufDieSeiteAsync(int benutzerId, int? turnierId)
    {
        var turniere = await _zuordnungen.TurniereAbrufenAsync(benutzerId);
        return turniere.Count == 0 || turniere.Any(t => t.TurnierId == turnierId);
    }

    private HelferZugangZeile Zeile(BenutzerAnzeige zugang) => new()
    {
        Id = zugang.Id,
        Bezeichnung = zugang.Name,
        GueltigBis = zugang.GueltigBis,
        Frist = zugang.GueltigBis is { } frist ? $"bis {Formular.Ortszeit(frist):dd.MM.yyyy HH:mm}" : "unbefristet",
        IstAppAdministrator = zugang.IstAppAdministrator,
        Zustand = zugang.Zustand,
    };

    partial void OnAusgewaehltChanged(HelferZugangZeile? value)
    {
        // Code und PIN gehören zum vorigen Eintrag
        Code.Verbergen();
        _wechsel.Gewaehlt(value);
        OnPropertyChanged(nameof(RibbonZusatzGruppen));
    }

    private void FormularFuellen(HelferZugangZeile? zeile)
    {
        _wechsel.Merken(zeile);
        Fehlermeldung = null;
        _formularTurnierId = GewaehltesTurnier?.Id ?? 0;
        if (zeile is null)
            Formular.Leeren();
        else
            Formular.Zeigen(zeile.Bezeichnung, zeile.GueltigBis, neu: false);
    }

    /// <summary>Auswahl und Formular nach einem Vorgang neu setzen, ohne Rückfrage.</summary>
    private void AuswahlSetzen(int? id)
    {
        var zeile = Zugaenge.FirstOrDefault(z => z.Id == id);
        using (_wechsel.Stumm()) Ausgewaehlt = zeile;
        FormularFuellen(zeile);
    }

    // ── Befehle ───────────────────────────────────────────────────────────────

    [RelayCommand(CanExecute = nameof(KannNeu))]
    private async Task Neu()
    {
        if (!await _wechsel.KlaerenAsync() || GewaehltesTurnier is not { } turnier) return;
        using (_wechsel.Stumm()) Ausgewaehlt = null;
        _wechsel.Merken(null);
        Fehlermeldung = null;
        _formularTurnierId = turnier.Id;
        Formular.Zeigen("", _service.Fristvorschlag(turnier.Enddatum), neu: true);
    }

    [RelayCommand(CanExecute = nameof(KannSpeichern))]
    private async Task Speichern()
    {
        if (Formular.Eingabe() is not { } eingabe) return;
        using var vorgang = _logger.Vorgang("Helfer-Zugänge: speichern", "Zugang wird gespeichert …");
        await AusfuehrenAsync(async () =>
        {
            int id = Formular.IstNeu ? await AnlegenAsync(eingabe) : _wechsel.Gezeigt!.Id;
            if (!Formular.IstNeu)
                await _service.AktualisierenAsync(id, eingabe with { IstAppAdministrator = _wechsel.Gezeigt!.IstAppAdministrator });
            await ZugaengeLadenAsync(_formularTurnierId);
            AuswahlSetzen(id);
        });
    }

    private async Task<int> AnlegenAsync(BenutzerkontoEingabe eingabe)
    {
        int id = await _service.AnlegenAsync(eingabe);
        await _zuordnungen.ZuordnenAsync([id], [_formularTurnierId], Benutzergruppe.Zuschauer);
        return id;
    }

    [RelayCommand(CanExecute = nameof(KannAbbrechen))]
    private void Abbrechen() => FormularFuellen(_wechsel.Aktuell);

    [RelayCommand(CanExecute = nameof(KannLoeschen))]
    private async Task Loeschen()
    {
        if (Ausgewaehlt is not { } zeile || !await _dialog.BestaetigenAsync("Zugang löschen",
                $"Soll „{zeile}“ gelöscht werden? Ein angemeldetes Gerät wird abgemeldet.", "Löschen"))
            return;
        using var vorgang = _logger.Vorgang($"Helfer-Zugänge: löschen (#{zeile.Id})", "Zugang wird gelöscht …");
        await AusfuehrenAsync(async () =>
        {
            await _service.LoeschenAsync(zeile.Id);
            await ZugaengeLadenAsync(_formularTurnierId);
            AuswahlSetzen(null);
        });
    }

    [RelayCommand(CanExecute = nameof(KannZugangAendern))]
    private async Task SperreUmschalten()
    {
        if (Ausgewaehlt is not { } zeile) return;
        bool sperren = zeile.Zustand != BenutzerZustand.Deaktiviert;
        if (sperren && !await _dialog.BestaetigenAsync("Zugang sperren",
                $"Soll „{zeile}“ gesperrt werden? Ein angemeldetes Gerät wird abgemeldet.", "Sperren"))
            return;
        using var vorgang = _logger.Vorgang($"Helfer-Zugänge: {(sperren ? "sperren" : "entsperren")} (#{zeile.Id})");
        await AusfuehrenAsync(async () =>
        {
            await _service.DeaktiviertSetzenAsync(zeile.Id, sperren);
            await ZugaengeLadenAsync(_formularTurnierId);
            AuswahlSetzen(zeile.Id);
        });
    }

    [RelayCommand(CanExecute = nameof(KannZugangAendern))]
    private async Task NeuerCode()
    {
        if (Ausgewaehlt is not { } zeile || !await _dialog.BestaetigenAsync("Neuen Code erzeugen",
                $"Für „{zeile}“ gelten QR-Code und PIN dann nicht mehr. Ein angemeldetes Gerät wird abgemeldet.",
                "Neuer Code"))
            return;
        using var vorgang = _logger.Vorgang($"Helfer-Zugänge: neuer Code (#{zeile.Id})");
        await AusfuehrenAsync(async () =>
        {
            await _service.CodeErneuernAsync(zeile.Id);
            await ZugaengeLadenAsync(_formularTurnierId);
            AuswahlSetzen(zeile.Id);
            await Code.ZeigenAsync(zeile.Id);
        });
    }

    [RelayCommand(CanExecute = nameof(KannCodeZeigen))]
    private async Task CodeZeigen()
    {
        if (Ausgewaehlt is not { } zeile) return;
        using var vorgang = _logger.Vorgang($"Helfer-Zugänge: Code zeigen (#{zeile.Id})");
        await AusfuehrenAsync(() => Code.ZeigenAsync(zeile.Id));
    }

    [RelayCommand]
    private void CodeVerbergen() => Code.Verbergen();

    private async Task AusfuehrenAsync(Func<Task> vorgang)
    {
        Fehlermeldung = null;
        try
        {
            await vorgang();
        }
        catch (Exception ex)
        {
            Fehlermeldung = ex.Message;
        }
    }

    private bool KannNeu() => GewaehltesTurnier is not null;
    private bool KannSpeichern() => Formular.KannSpeichern;
    private bool KannAbbrechen() => HatUngespeicherteAenderungen;
    private bool KannLoeschen() => Ausgewaehlt is not null;
    private bool KannCodeZeigen() => Ausgewaehlt is not null;
    // Sperren und neuer Code laden neu: Ungespeicherte Eingaben gingen dabei verloren
    private bool KannZugangAendern() => Ausgewaehlt is not null && !Formular.IsDirty;

    private void AufFormularGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        SpeichernCommand.NotifyCanExecuteChanged();
        AbbrechenCommand.NotifyCanExecuteChanged();
        SperreUmschaltenCommand.NotifyCanExecuteChanged();
        NeuerCodeCommand.NotifyCanExecuteChanged();
        // Für den Rahmen: Der fragt vor dem Verlassen nach (Web) und zeigt den ungespeicherten Stand
        OnPropertyChanged(nameof(HatUngespeicherteAenderungen));
    }
}
