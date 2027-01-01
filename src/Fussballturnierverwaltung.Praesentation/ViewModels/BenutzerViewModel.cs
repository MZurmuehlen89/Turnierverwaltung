using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

public enum BenutzerFilter { Aktive, Deaktivierte, Alle }

public sealed record BenutzerFilterOption(BenutzerFilter Wert, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Seite „Benutzer“ (#847): anlegen, ändern, QR-Code und PIN zeigen, deaktivieren, neuen Code erzeugen,
/// anonymisieren, löschen und den Turnieren zuordnen. Nur für den App-Administrator; das Menü bietet sie anderen nicht an,
/// die Dienste weisen sie ab.</summary>
public partial class BenutzerViewModel
    : ViewModelBase, IRibbonAware, IHatUngespeicherteAenderungen, IHatBereichsbild
{
    private readonly BenutzerkontoService _service;
    private readonly IDialogService _dialog;
    private readonly ILogger<BenutzerViewModel> _logger;
    private readonly AuswahlWechsel<BenutzerZeile> _wechsel;
    // Seite und Turnierliste teilen sich den DbContext: Schnelles Weiterblättern startet sonst zwei Abfragen darauf
    private readonly DbContextReentrancySchutz _schutz = new();
    private readonly Eingabesperre _sperre;
    private List<BenutzerZeile> _alle = [];

    [ObservableProperty] private ObservableCollection<BenutzerZeile> _benutzer = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoeschenCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeaktivierenUmschaltenCommand))]
    [NotifyCanExecuteChangedFor(nameof(NeuerCodeCommand))]
    [NotifyCanExecuteChangedFor(nameof(AnonymisierenCommand))]
    [NotifyCanExecuteChangedFor(nameof(CodeZeigenCommand))]
    [NotifyPropertyChangedFor(nameof(LoeschHinweis))]
    private BenutzerZeile? _ausgewaehlt;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilterAuswahl))]
    private BenutzerFilter _filter = BenutzerFilter.Aktive;

    [ObservableProperty] private bool _istLadend;
    [ObservableProperty] private string? _fehlermeldung;

#pragma warning disable S107 // Die Seite verbindet Verwaltung, Formular, Codeanzeige und Turnierliste; die letzten drei sind schon Kind-ViewModels
    public BenutzerViewModel(
        BenutzerkontoService service, IDialogService dialog, BenutzerFormularViewModel formular, ZugangCodeViewModel code,
        ZuordnungslisteViewModel turniere, ILogger<BenutzerViewModel> logger)
#pragma warning restore S107
    {
        _service = service;
        _dialog = dialog;
        _logger = logger;
        Formular = formular;
        Code = code;
        Turniere = turniere;
        Turniere.DbContextSchutz = _schutz;
        _sperre = new(() => OnPropertyChanged(nameof(EingabeFrei)));
        _wechsel = new(dialog, () => HatUngespeicherteAenderungen, SpeichernCommand,
            z => Ausgewaehlt = z, id => _alle.FirstOrDefault(z => z.Id == id), FormularFuellen);
        Formular.PropertyChanged += AufFormularGeaendert;
        Turniere.PropertyChanged += AufTurniereGeaendert;
    }

    public BenutzerFormularViewModel Formular { get; }
    public ZugangCodeViewModel Code { get; }
    public ZuordnungslisteViewModel Turniere { get; }

    public IReadOnlyList<BenutzerFilterOption> Filteroptionen { get; } =
    [
        new(BenutzerFilter.Aktive, "Aktive"),
        new(BenutzerFilter.Deaktivierte, "Deaktivierte"),
        new(BenutzerFilter.Alle, "Alle"),
    ];

    public BenutzerFilterOption? FilterAuswahl
    {
        get => Filteroptionen.First(o => o.Wert == Filter);
        set
        {
            // Die ComboBox schreibt beim Laden null zurück (WinUI-Fallstrick): Der Filter bleibt
            if (value is null) OberflaechenTakt.Einreihen(() => OnPropertyChanged());
            else Filter = value.Wert;
        }
    }

    /// <summary>Während des Speicherns nimmt die Seite keine Eingaben an.</summary>
    public bool EingabeFrei => !_sperre.IstGesperrt;

    public bool HatKeinenBenutzer => Benutzer.Count == 0;
    public bool IstAnonymisiert => Ausgewaehlt?.IstAnonymisiert == true;
    public string? LoeschHinweis => Ausgewaehlt?.LoeschHinweis;
    public bool ZeigtAuswahlHinweis => !Formular.Aktiv && !IstAnonymisiert;

    // ── IRibbonAware ──────────────────────────────────────────────────────────
    public string RibbonTabTitel => "Benutzer";
    public string? Bereichsbild => "bereich-wartung";
    public ICommand? NeuBefehl => NeuCommand;
    public ICommand? SpeichernBefehl => SpeichernCommand;
    public ICommand? AbbrechenBefehl => AbbrechenCommand;
    public ICommand? LoeschenBefehl => LoeschenCommand;
    public IReadOnlyList<RibbonGruppe> RibbonZusatzGruppen =>
    [
        new RibbonGruppe
        {
            Header = "Benutzer",
            Aktionen =
            [
                new RibbonAktion
                {
                    Header = Ausgewaehlt?.Zustand == BenutzerZustand.Deaktiviert ? "Aktivieren" : "Deaktivieren",
                    AutomationId = "Befehlsleiste.BenutzerDeaktivieren",
                    Befehl = DeaktivierenUmschaltenCommand,
                    Symbol = Ausgewaehlt?.Zustand == BenutzerZustand.Deaktiviert ? Symbol.Bestaetigen : Symbol.Abbrechen,
                },
                new RibbonAktion
                {
                    Header = "Neuer Code",
                    AutomationId = "Befehlsleiste.BenutzerNeuerCode",
                    Befehl = NeuerCodeCommand,
                    Symbol = Symbol.Erneuern,
                },
                new RibbonAktion
                {
                    Header = "Anonymisieren",
                    AutomationId = "Befehlsleiste.BenutzerAnonymisieren",
                    Befehl = AnonymisierenCommand,
                    Symbol = Symbol.Anonymisieren,
                },
            ],
        },
    ];

    public bool HatUngespeicherteAenderungen => Formular is { Aktiv: true, IsDirty: true } || Turniere.HatAenderungen;

    public override Task LaufendeArbeitAbwartenAsync() => _schutz.LeerlaufAbwartenAsync();

    public override async Task AktivierenAsync()
    {
        IstLadend = true;
        try
        {
            using (await _schutz.BetretenAsync())
                await LadenAsync();
        }
        finally
        {
            IstLadend = false;
        }
    }

    private async Task LadenAsync()
    {
        _alle = [.. (await _service.AlleAbrufenAsync()).Select(Zeile)];
        Filtern();
    }

    private void Filtern()
    {
        Benutzer = new(_alle.Where(z => Filter == BenutzerFilter.Alle || z.IstDeaktiviert == (Filter == BenutzerFilter.Deaktivierte)));
        OnPropertyChanged(nameof(HatKeinenBenutzer));
    }

    partial void OnFilterChanged(BenutzerFilter value)
    {
        int? id = Ausgewaehlt?.Id;
        Filtern();
        // Im Web leert keine Liste die Auswahl selbst: Was der Filter ausblendet, ist nicht mehr gewählt
        if (id is not null && !HatUngespeicherteAenderungen)
            AuswahlSetzen(Benutzer.Any(z => z.Id == id) ? id : null);
    }

    private BenutzerZeile Zeile(BenutzerAnzeige konto) => new()
    {
        Id = konto.Id,
        Name = konto.Name,
        GueltigBis = konto.GueltigBis,
        Frist = konto.GueltigBis is { } frist ? $"bis {Formular.Ortszeit(frist):dd.MM.yyyy HH:mm}" : "unbefristet",
        IstAppAdministrator = konto.IstAppAdministrator,
        IstZugeordnet = konto.IstZugeordnet,
        Zustand = konto.Zustand,
        ZuletztAngemeldet = "Zuletzt angemeldet: "
            + (konto.LetzteAnmeldung is { } zuletzt ? $"{Formular.Ortszeit(zuletzt):dd.MM.yyyy HH:mm}" : "noch nie"),
    };

    partial void OnAusgewaehltChanged(BenutzerZeile? value)
    {
        // Code und PIN gehören zum vorigen Eintrag
        Code.Verbergen();
        _wechsel.Gewaehlt(value);
        OnPropertyChanged(nameof(RibbonZusatzGruppen));
        OnPropertyChanged(nameof(IstAnonymisiert));
        OnPropertyChanged(nameof(ZeigtAuswahlHinweis));
    }

    private void FormularFuellen(BenutzerZeile? zeile)
    {
        _wechsel.Merken(zeile);
        Fehlermeldung = null;
        if (zeile is null || zeile.IstAnonymisiert)
            Formular.Leeren();
        else
            Formular.Zeigen(new(zeile.Name, zeile.GueltigBis, zeile.IstAppAdministrator));
        OnPropertyChanged(nameof(ZeigtAuswahlHinweis));
        _ = TurniereZeigenAsync(zeile);
    }

    private async Task TurniereZeigenAsync(BenutzerZeile? zeile)
    {
        Turniere.Leeren();
        if (zeile is null || zeile.IstAnonymisiert) return;
        await _schutz.AusfuehrenAsync(
            () => Turniere.AmBenutzerAsync(zeile.Id, aktiv: !zeile.IstDeaktiviert),
            ex => Fehlermeldung = Fehlertext.Fuer(ex),
            () => ReferenceEquals(_wechsel.Gezeigt, zeile));
    }

    /// <summary>Auswahl und Formular nach einem Vorgang neu setzen, ohne Rückfrage.</summary>
    private void AuswahlSetzen(int? id)
    {
        var zeile = Benutzer.FirstOrDefault(z => z.Id == id);
        using (_wechsel.Stumm()) Ausgewaehlt = zeile;
        FormularFuellen(zeile);
    }

    // ── Befehle ───────────────────────────────────────────────────────────────

    [RelayCommand]
    private async Task Neu()
    {
        if (!await _wechsel.KlaerenAsync()) return;
        using (_wechsel.Stumm()) Ausgewaehlt = null;
        FormularFuellen(null);
        Formular.Neu();
        OnPropertyChanged(nameof(ZeigtAuswahlHinweis));
    }

    [RelayCommand(CanExecute = nameof(KannSpeichern))]
    private async Task Speichern()
    {
        if (Formular.Eingabe() is not { } eingabe) return;
        using var sperre = _sperre.Sperren();
        using var vorgang = _logger.Vorgang("Benutzer: speichern", "Benutzer wird gespeichert …");
        await AendernAsync(async () =>
        {
            // Erst die Turniere: Scheitert danach das Konto, liest „Abbrechen“ sie frisch. Andersherum bliebe die veraltete
            // Zeile aus der Benutzerliste stehen
            await Turniere.AenderungenSpeichernAsync();
            if (!Formular.IstNeu)
            {
                var bisher = _wechsel.Gezeigt!;
                if (Formular.IsDirty)
                    await _service.AktualisierenAsync(bisher.Id, eingabe,
                        new(bisher.Name, bisher.GueltigBis, bisher.IstAppAdministrator));
                return bisher.Id;
            }
            int id = await _service.AnlegenAsync(eingabe);
            // Ein neuer Benutzer ist aktiv: Unter „Deaktivierte“ wäre er nicht zu sehen
            if (Filter == BenutzerFilter.Deaktivierte) Filter = BenutzerFilter.Aktive;
            return id;
        });
    }

    [RelayCommand(CanExecute = nameof(KannAbbrechen))]
    private void Abbrechen() => FormularFuellen(_wechsel.Aktuell);

    [RelayCommand(CanExecute = nameof(KannLoeschen))]
    private async Task Loeschen()
    {
        if (Ausgewaehlt is not { } zeile || !await _dialog.BestaetigenAsync("Benutzer löschen",
                $"Soll „{zeile}“ gelöscht werden? Ein angemeldetes Gerät wird abgemeldet. Das lässt sich nicht "
                + "rückgängig machen.", "Löschen"))
            return;
        using var vorgang = _logger.Vorgang($"Benutzer: löschen (#{zeile.Id})", "Benutzer wird gelöscht …");
        await AendernAsync(async () =>
        {
            await _service.LoeschenAsync(zeile.Id);
            return zeile.Id;
        });
        // Abgewiesen, weil inzwischen jemand zugeordnet hat: Turniere und Hinweis zeigen den neuen Stand
        if (Fehlermeldung is not null) await TurniereZeigenAsync(Ausgewaehlt);
    }

    [RelayCommand(CanExecute = nameof(KannAendern))]
    private async Task DeaktivierenUmschalten()
    {
        if (Ausgewaehlt is not { } zeile) return;
        bool deaktivieren = zeile.Zustand != BenutzerZustand.Deaktiviert;
        if (deaktivieren && !await _dialog.BestaetigenAsync("Benutzer deaktivieren",
                $"Soll „{zeile}“ deaktiviert werden? Ein angemeldetes Gerät wird abgemeldet.", "Deaktivieren"))
            return;
        using var vorgang = _logger.Vorgang($"Benutzer: {(deaktivieren ? "deaktivieren" : "aktivieren")} (#{zeile.Id})");
        await AendernAsync(async () =>
        {
            await _service.DeaktiviertSetzenAsync(zeile.Id, deaktivieren);
            return zeile.Id;
        });
    }

    [RelayCommand(CanExecute = nameof(KannAendern))]
    private async Task NeuerCode()
    {
        if (Ausgewaehlt is not { } zeile || !await _dialog.BestaetigenAsync("Neuen Code erzeugen",
                $"Für „{zeile}“ gelten QR-Code und PIN dann nicht mehr. Ein angemeldetes Gerät wird abgemeldet."
                + (zeile.GueltigBis is null ? ""
                    : $" Endet die Frist früher, wird sie auf {BenutzerkontoService.NEUER_CODE_GILT.TotalHours} Stunden ab jetzt verlängert."),
                "Neuer Code"))
            return;
        using var vorgang = _logger.Vorgang($"Benutzer: neuer Code (#{zeile.Id})");
        await AendernAsync(async () =>
        {
            await _service.CodeErneuernAsync(zeile.Id);
            return zeile.Id;
        });
        if (Fehlermeldung is null && Ausgewaehlt?.Id == zeile.Id) await CodeZeigen();
    }

    [RelayCommand(CanExecute = nameof(KannAendern))]
    private async Task Anonymisieren()
    {
        if (Ausgewaehlt is not { } zeile || !await _dialog.BestaetigenAsync("Benutzer anonymisieren",
                $"Soll „{zeile}“ anonymisiert werden? Name, QR-Code, PIN und Turniere werden entfernt, ein angemeldetes Gerät "
                + $"wird abgemeldet. Die Nummer {zeile.Kennung} bleibt. Das lässt sich nicht rückgängig machen.",
                "Anonymisieren"))
            return;
        using var vorgang = _logger.Vorgang($"Benutzer: anonymisieren (#{zeile.Id})", "Benutzer wird anonymisiert …");
        await AendernAsync(async () =>
        {
            await _service.AnonymisierenAsync(zeile.Id);
            return zeile.Id;
        });
    }

    [RelayCommand(CanExecute = nameof(KannCodeZeigen))]
    private async Task CodeZeigen()
    {
        if (Ausgewaehlt is not { } zeile) return;
        using var vorgang = _logger.Vorgang($"Benutzer: Code zeigen (#{zeile.Id})");
        Fehlermeldung = null;
        try
        {
            using var schutz = await _schutz.BetretenAsync();
            // Während des Wartens kann ein anderer gewählt worden sein: Sein Name stünde über diesem Code
            if (Ausgewaehlt?.Id != zeile.Id) return;
            await Code.ZeigenAsync(zeile.Id, zeile.Zustand == BenutzerZustand.Abgelaufen);
        }
        catch (Exception ex)
        {
            Fehlermeldung = Fehlertext.Fuer(ex);
        }
    }

    [RelayCommand]
    private void CodeVerbergen() => Code.Verbergen();

    /// <summary>Ändert, lädt neu und wählt den Benutzer wieder, sofern der Filter ihn noch zeigt.</summary>
    private async Task AendernAsync(Func<Task<int>> aendern)
    {
        Fehlermeldung = null;
        try
        {
            int id;
            using (await _schutz.BetretenAsync())
            {
                id = await aendern();
                await LadenAsync();
            }
            AuswahlSetzen(id);
        }
        catch (Exception ex)
        {
            Fehlermeldung = Fehlertext.Fuer(ex);
        }
    }

    // Auch nur geänderte Turniere verlangen ein fehlerfreies Formular: Speichern schreibt beides
    private bool KannSpeichern() => Formular is { Aktiv: true, Fehler.Count: 0 } && HatUngespeicherteAenderungen;
    private bool KannAbbrechen() => HatUngespeicherteAenderungen;
    private bool KannLoeschen() => Ausgewaehlt is { IstLoeschbar: true };
    private bool KannCodeZeigen() => Ausgewaehlt is { IstAnonymisiert: false };
    // Deaktivieren, neuer Code und Anonymisieren laden neu: Ungespeicherte Eingaben gingen dabei verloren
    private bool KannAendern() => Ausgewaehlt is { IstAnonymisiert: false } && !HatUngespeicherteAenderungen;

    private void AufTurniereGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ZuordnungslisteViewModel.HatAenderungen)) AenderungsstandMelden();
        // Nur eine geladene Liste sagt etwas; beim Leeren bleibt der Stand aus der Benutzerliste. Was nur in der Liste
        // entfernt ist, sperrt „Löschen“ weiter
        if (e.PropertyName != nameof(ZuordnungslisteViewModel.HatGespeicherteZuordnung) || !Turniere.IstBelegt
            || _wechsel.Gezeigt is not { } zeile)
            return;
        zeile.IstZugeordnet = Turniere.HatGespeicherteZuordnung;
        LoeschenCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(LoeschHinweis));
    }

    private void AufFormularGeaendert(object? sender, PropertyChangedEventArgs e) => AenderungsstandMelden();

    private void AenderungsstandMelden()
    {
        SpeichernCommand.NotifyCanExecuteChanged();
        AbbrechenCommand.NotifyCanExecuteChanged();
        DeaktivierenUmschaltenCommand.NotifyCanExecuteChanged();
        NeuerCodeCommand.NotifyCanExecuteChanged();
        AnonymisierenCommand.NotifyCanExecuteChanged();
        // Für den Rahmen: Der fragt vor dem Verlassen nach (Web) und zeigt den ungespeicherten Stand
        OnPropertyChanged(nameof(HatUngespeicherteAenderungen));
    }
}
