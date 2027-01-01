using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Turnierbaum;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Microsoft.Extensions.Logging;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>
/// Workspace für die Vorbelegung einer Runde mit <see cref="Auslosungsart.Manuell"/> (Issue #297, Nachfolger
/// von #251 auf Instanzebene) — bewusst eine reine <see cref="ObservableObject"/>-Helferklasse statt
/// ViewModelBase (Precedent: <see cref="TurnierTabKoordinator"/>), gehostet von <see cref="VorbelegungViewModel"/>
/// — eine Instanz je aktuell bearbeiteter Runde, kein DI-Lifetime (per <c>new</c> erzeugt).
///
/// 1:1 aus Wpf/ViewModels/ManuellePaarungWorkspaceViewModel.cs portiert und arbeitet direkt gegen
/// <see cref="Domain.Entitaeten.Spiele.Spiel"/>/<see cref="Auslosung"/> statt gegen die mit #294 entfallene
/// <c>VorlagenPaarung</c>-Entität — funktioniert für Vorlage- UND Turnier-Status identisch (der einzige
/// Status-abhängige Punkt ist die Teilnehmerpool-Quelle in <see cref="VorbelegungsTeilnehmerpool"/>: eine Vorlage hat noch
/// keine echten Teilnehmer, daher generische Platzhalter statt echter Mannschaften für die erste Runde ohne
/// eingehende Übergangsregeln). Kein DB-Schreibzugriff vor "Abschließen" — die <see cref="Auslosung"/>-Entität
/// wird erst dabei lazy angelegt.
/// </summary>
public partial class VorbelegungWorkspace : ObservableObject
{
    private readonly AuslosungService _auslosungService;
    private readonly SpielplanErsetzenRueckfrage _spielplanRueckfrage;
    private readonly TurnierBaumService _baumService;
    private readonly ILogger _logger;
    private readonly DbContextReentrancySchutz _dbContextSchutz;
    private readonly VorbelegungsTeilnehmerpool _teilnehmerpool;
    private readonly KonfliktViewModel _konflikt;
    private readonly int _instanzId;
    private readonly bool _darfAendern;

    /// <summary>Bereits vorhandene Manuell-Auslosung dieser Runde (inkl. Ergebnisse/Regeln), oder null,
    /// solange noch nichts abgeschlossen wurde — dann existiert noch keine <see cref="Auslosung"/>-Zeile.</summary>
    private Auslosung? _auslosung;

    public TurnierRunde Runde { get; }

    /// <summary>Raster, verfügbare Teilnehmer und Platzieren von Hand — ohne Datenbank.</summary>
    public Platzbelegung Belegung { get; }

    [ObservableProperty] private string? _fehlermeldung;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstBearbeitbar))]
    [NotifyPropertyChangedFor(nameof(HatUngespeicherteAenderungen))]
    [NotifyCanExecuteChangedFor(nameof(AbschliessenCommand))]
    [NotifyCanExecuteChangedFor(nameof(ZuruecksetzenCommand))]
    private bool _istAbgeschlossen;

    /// <summary>Ohne Recht (#659) zeigt das Raster nur an, wie nach dem Abschließen.</summary>
    public bool IstBearbeitbar => _darfAendern && !IstAbgeschlossen;

    /// <summary>Bis die Runde zum ersten Mal geladen ist; ein Neuladen nach Abschließen oder Zurücksetzen lässt
    /// das Raster stehen.</summary>
    [ObservableProperty] private bool _istLadend = true;

    /// <summary>Meldet dem Host (<see cref="VorbelegungViewModel"/>) eine Änderung, die dessen
    /// Runden-Statusliste betrifft (Abschließen/Zurücksetzen).</summary>
    public event Action? Geaendert;

    public bool HatUngespeicherteAenderungen => !IstAbgeschlossen && Belegung.TeamsZugewiesen > 0;

#pragma warning disable S107 // #445: Abschließen und Zurücksetzen brauchen Auslosung, Spielplan-Rückfrage und Turnierbaum in einem Ablauf unter einem Schutz; ein Parameter-Objekt würde nur die Zahl verstecken
    public VorbelegungWorkspace(
        AuslosungService auslosungService,
        SpielplanErsetzenRueckfrage spielplanRueckfrage,
        TurnierBaumService baumService,
        ILogger logger,
        DbContextReentrancySchutz dbContextSchutz,
        VorbelegungsTeilnehmerpool teilnehmerpool,
        KonfliktViewModel konflikt,
        int instanzId,
        TurnierRunde runde,
        bool darfAendern = true)
#pragma warning restore S107
    {
        _logger = logger;
        _dbContextSchutz = dbContextSchutz;
        _auslosungService = auslosungService;
        _spielplanRueckfrage = spielplanRueckfrage;
        _baumService = baumService;
        _teilnehmerpool = teilnehmerpool;
        _konflikt = konflikt;
        _instanzId = instanzId;
        _darfAendern = darfAendern;
        Runde = runde;
        // Keine Regelprüfung (#463): hier werden Platzhalter gepaart ("1. Gruppe A"), die kein Land und meist keine
        // eindeutige Gruppe haben, und die Paarungen bilden ein Reglement ab. Die Prüfung in der Platzbelegung
        // bleibt für die manuelle Auslosung mit echten Mannschaften (#482).
        Belegung = new Platzbelegung(runde.Rundenart, runde.GruppenAnzahl, regelWirkt: _ => false);
        Belegung.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(Platzbelegung.BelegungVollstaendig)) return;
            AbschliessenCommand.NotifyCanExecuteChanged();
            OnPropertyChanged(nameof(HatUngespeicherteAenderungen)); // jeder Zug meldet die Vollständigkeit
        };
    }

    /// <summary>Lädt die Runde unter dem gemeinsamen Schutz (#416) — für den Aufruf von außerhalb einer
    /// geschützten Aktion (Rundenwechsel). Abschließen/Zurücksetzen halten den Schutz schon und rufen
    /// <see cref="LadenAsync"/> direkt auf.</summary>
    public async Task GeschuetztLadenAsync()
    {
        using var schutz = await _dbContextSchutz.BetretenAsync();
        try { await LadenAsync(); }
        finally { IstLadend = false; }
    }

    private async Task LadenAsync()
    {
        using var vorgang = _logger.Vorgang($"Vorbelegung: Runde laden (Runde {Runde.Id})", "Runde wird geladen …");
        Fehlermeldung = null;
        Belegung.RegelmeldungLoeschen();
        try
        {
            var alle = await _auslosungService.AlleNachInstanzAbrufenAsync(_instanzId);
            var bestehende = alle.FirstOrDefault(a => a.TurnierRundeId == Runde.Id);
            _auslosung = bestehende is not null ? await _auslosungService.FindenNachIdAsync(bestehende.Id) : null;

            IstAbgeschlossen = _auslosung?.Status == AuslosungsStatus.Abgeschlossen;

            Belegung.BezeichnungSetzen(_teilnehmerpool.BezeichnungFuer(Runde));
            Belegung.PlatzhalterTextSetzen(name => _teilnehmerpool.PlatzhalterText(name, Runde));
            var platzhalter = await _teilnehmerpool.PlatzhalterAusVorrundenAsync(Runde);
            var teamsBenoetigt = platzhalter?.Count ?? Runde.EingangsMannschaftsanzahl;

            if (_auslosung is { Status: AuslosungsStatus.Abgeschlossen } abgeschlossene)
                Belegung.AbgeschlossenAufbauen(abgeschlossene.Ergebnisse, teamsBenoetigt);
            else
                Belegung.LeerAufbauen(
                    platzhalter ?? await _teilnehmerpool.TeilnehmerOhneVorgaengerAsync(Runde), teamsBenoetigt);
            if (!_darfAendern) Belegung.Sperren();
        }
        catch (Exception ex) { Fehlermeldung = Fehlertext.Fuer(ex); }
    }

    // ── Abschließen / Zurücksetzen ───────────────────────────────────────────

    [RelayCommand(CanExecute = nameof(KannAbschliessen))]
    private async Task Abschliessen()
    {
        MeldungenSchliessen();
        Belegung.RegelmeldungLoeschen();
        // Schon die Rückfrage liest den Spielplan — der Schutz gilt ab hier bis nach dem Neuladen (#416).
        using var schutz = await _dbContextSchutz.BetretenAsync();
        try
        {
            var paarungen = Belegung.AlsPaarungsEingaben();
            if (!await ErgebnisVerlustBestaetigtAsync()) return;

            // Erst ab hier messen — die Rückfrage davor wartet auf den Nutzer.
            using var vorgang = _logger.Vorgang($"Vorbelegung: Paarung abschließen (Runde {Runde.Id}, {paarungen.Count} Einträge)", "Paarungen werden gespeichert …");

            _auslosung ??= await _auslosungService.ErstellenAsync(new AuslosungErstellenEingabe(
                _instanzId, Runde.Id, Runde.Name, Auslosungsart.Manuell, IstAutomatisch: false));

            // Der Service ersetzt dabei auch den Spielplan der Runde und zieht die Folgerunden nach (#411).
            using (_logger.Vorgang($"Vorbelegung: Paarungen speichern, Spielplan generieren (Auslosung {_auslosung.Id})"))
                await _auslosungService.ManuelleErgebnisseAbschliessenAsync(_auslosung.Id, paarungen);
            await TurnierBaumAktualisierenAsync();
            await LadenAsync();
            Geaendert?.Invoke();
        }
        catch (KonfliktException ex) { await _konflikt.ZeigenAsync(ex.Konflikt, "Deine Paarungen sind nicht gespeichert."); }
        catch (Exception ex) { Fehlermeldung = Fehlertext.Fuer(ex); }
    }

    [RelayCommand(CanExecute = nameof(KannZuruecksetzen))]
    private async Task Zuruecksetzen()
    {
        if (_auslosung is null) return;
        MeldungenSchliessen();
        using var schutz = await _dbContextSchutz.BetretenAsync();
        try
        {
            // Wie bei der Auslosung (#405): nachfragen nur, wenn Ergebnisse oder Folgerunden betroffen sind.
            if (!await _spielplanRueckfrage.ZuruecksetzenBestaetigtAsync(
                    _instanzId, Runde.Id, "Vorbelegung zurücksetzen", Runde.Name)) return;

            using var vorgang = _logger.Vorgang($"Vorbelegung: zurücksetzen (Runde {Runde.Id}, Auslosung {_auslosung.Id})", "Vorbelegung wird zurückgesetzt …");
            using (_logger.Vorgang($"Vorbelegung: Auslosung zurücksetzen (Auslosung {_auslosung.Id})"))
                await _auslosungService.ZuruecksetzenAsync(_auslosung.Id);
            await TurnierBaumAktualisierenAsync();
            await LadenAsync();
            Geaendert?.Invoke();
        }
        catch (KonfliktException ex) { await _konflikt.ZeigenAsync(ex.Konflikt); }
        catch (Exception ex) { Fehlermeldung = Fehlertext.Fuer(ex); }
    }

    private void MeldungenSchliessen()
    {
        Fehlermeldung = null;
        _konflikt.Schliessen();
    }

    private bool KannAbschliessen() => IstBearbeitbar && Belegung.BelegungVollstaendig;
    private bool KannZuruecksetzen() => _darfAendern && IstAbgeschlossen;

    private Task<bool> ErgebnisVerlustBestaetigtAsync() =>
        _spielplanRueckfrage.ErgebnisVerlustBestaetigtAsync(
            Runde.Id, "Paarung abschließen", "Das Abschließen", "abschließen");

    private async Task TurnierBaumAktualisierenAsync()
    {
        using var vorgang = _logger.Vorgang($"Vorbelegung: Turnierbaum aktualisieren (Instanz {_instanzId})");
        await _baumService.NachSpielplanAenderungAktualisierenAsync(_instanzId);
    }
}
