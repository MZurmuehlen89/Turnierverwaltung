using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Microsoft.Extensions.Logging;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>
/// "Spielplan &amp; Baum"-Tab der Turnierdurchführung (#301, ersetzt den Platzhalter aus #299) —
/// Composite aus <see cref="SpielplanViewModel"/> (links) und <see cref="TurnierBaumViewModel"/>
/// (rechts), portiert aus Wpf/ViewModels/TurnierBereichViewModel.cs. Anders als das WPF-Original hält
/// dieses ViewModel KEINE eigene Instanzliste/-auswahl — die geteilte Instanzauswahl kommt von
/// <see cref="TurnierdurchfuehrungViewModel"/> über <see cref="InstanzSetzenAsync"/> (Precedent:
/// <see cref="AuslosungViewModel.InstanzSetzenAsync"/>, gleiches Muster aus #300).
/// </summary>
public partial class SpielplanUndBaumViewModel : ViewModelBase, IRibbonAware, IHatUngespeicherteAenderungen,
    IMannschaftsAnzeige, ISpielAnzeige
{
    private readonly TurnierFortschrittService _fortschrittService;
    private readonly ILogger<SpielplanUndBaumViewModel> _logger;
    private readonly ProtokollViewModel _protokoll;

    public SpielplanViewModel SpielplanVm { get; }
    public TurnierBaumViewModel TurnierBaumVm { get; }

    private TurnierInstanz? _instanz;

    /// <summary>#302: nur durchgereicht — <see cref="TurnierdurchfuehrungViewModel"/> fängt es ab und
    /// wechselt auf den Simulation-Tab (Precedent WPF-Original <c>TurnierBereichViewModel</c>).</summary>
    public event EventHandler<VorausgewaehlteSimulation>? AusfuehrlicheSimulationAngefordert;

    /// <summary>Ein K.-o.-Turnierbaum ergibt nur bei mehreren aufeinanderfolgenden Runden Sinn — eine
    /// Gruppenphase-/Liga-Tabelle ist aber auch bei genau einer Runde sinnvoll (Precedent aus dem
    /// WPF-Original, Nutzer-Feedback 2026-08-21).</summary>
    public bool ZeigeSplitAnsicht =>
        SpielplanVm.Runden.Count > 1 ||
        SpielplanVm.AusgewaehlteRunde?.Rundenart is
            Fussballturnierverwaltung.Domain.Enums.Rundenart.Gruppenphase or
            Fussballturnierverwaltung.Domain.Enums.Rundenart.Liga or
            Fussballturnierverwaltung.Domain.Enums.Rundenart.TopfLiga or
            Fussballturnierverwaltung.Domain.Enums.Rundenart.SchweizerSystem;

    /// <summary>Issue #238: Die Gesamtübersicht des Turnierbaums nimmt die ganze Seite ein — Rundenliste und
    /// Spielplan treten dafür zurück.</summary>
    public bool ZeigtBaumGesamtansicht => ZeigeSplitAnsicht && TurnierBaumVm.IstGesamtansicht;
    public bool ZeigtSpielplan => !ZeigtBaumGesamtansicht;
    public bool ZeigtTrenner => ZeigeSplitAnsicht && !TurnierBaumVm.IstGesamtansicht;

    private void AnsichtGeaendert()
    {
        OnPropertyChanged(nameof(ZeigeSplitAnsicht));
        OnPropertyChanged(nameof(ZeigtBaumGesamtansicht));
        OnPropertyChanged(nameof(ZeigtSpielplan));
        OnPropertyChanged(nameof(ZeigtTrenner));
    }

    public string? FortschrittAnzeige { get; private set; }

    public SpielplanUndBaumViewModel(
        TurnierFortschrittService fortschrittService,
        SpielplanViewModel spielplanVm,
        TurnierBaumViewModel turnierBaumVm,
        ProtokollViewModel protokoll,
        ILogger<SpielplanUndBaumViewModel> logger)
    {
        _protokoll = protokoll;
        _fortschrittService = fortschrittService;
        _logger = logger;
        SpielplanVm = spielplanVm;
        TurnierBaumVm = turnierBaumVm;

        TurnierBaumVm.RundeAngeklickt += (sender, rundeId) =>
        {
            var runde = SpielplanVm.Runden.FirstOrDefault(r => r.Id == rundeId);
            if (runde is not null)
                _ = SpielplanVm.RundeZeigenAsync(runde);
        };

        TurnierBaumVm.GruppeAngeklickt += (sender, gruppenNummer) => _ = SpielplanVm.GruppeZeigenAsync(gruppenNummer);

        TurnierBaumVm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TurnierBaumViewModel.IstGesamtansicht))
                AnsichtGeaendert();
        };

        SpielplanVm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SpielplanViewModel.AusgewaehlteGruppe) ||
                e.PropertyName == nameof(SpielplanViewModel.AusgewaehlteSpiel))
            {
                AktualisiereGruppenFokus();
            }

            // Mit dem Turnier wechseln auch die Rechte und damit die angebotenen Befehle (#659)
            if (e.PropertyName is nameof(SpielplanViewModel.RibbonZusatzGruppen)
                or nameof(SpielplanViewModel.NeuBefehl) or nameof(SpielplanViewModel.SpeichernBefehl)
                or nameof(SpielplanViewModel.AbbrechenBefehl) or nameof(SpielplanViewModel.LoeschenBefehl))
                OnPropertyChanged(e.PropertyName);

            if (e.PropertyName == nameof(SpielplanViewModel.AusgewaehlteRunde))
                AnsichtGeaendert();
        };

        SpielplanVm.AusfuehrlicheSimulationAngefordert += (sender, vorauswahl) =>
            AusfuehrlicheSimulationAngefordert?.Invoke(sender, vorauswahl);

        SpielplanVm.SpielstandGeaendertAsync = FortschrittAktualisierenAsync;
        SpielplanVm.RundeGeaendertAsync = TurnierBaumVm.AktualisiereFokusRundeAsync;
    }

    public async Task InstanzSetzenAsync(TurnierInstanz? instanz)
    {
        _instanz = instanz;
        await SpielplanVm.InstanzSetzenAsync(instanz);
        AnsichtGeaendert();
        await TurnierBaumVm.InstanzSetzenAsync(instanz);
        try
        {
            await FortschrittAktualisierenAsync();
        }
        catch (Exception ex)
        {
            // Die Anzeige gehörte sonst noch zum vorigen Turnier, und die folgenden Reiter lüden nicht (#836).
            _logger.LogError(ex, "Fortschritt laden fehlgeschlagen (Instanz {InstanzId}).", instanz?.Id);
            FortschrittAnzeige = null;
            OnPropertyChanged(nameof(FortschrittAnzeige));
            SpielplanVm.Fehlermeldung ??= Fehlertext.BereitsProtokolliert(ex);
        }
    }

    /// <summary>Kontextmenü „Alle Spiele des Teams anzeigen“ (#479) — die Gesamtübersicht des Baums verdeckt den
    /// Spielplan und tritt deshalb zurück.</summary>
    public Task MannschaftsSpieleAnzeigenAsync(int mannschaftId)
    {
        TurnierBaumVm.IstGesamtansicht = false;
        return SpielplanVm.MannschaftsSpieleZeigenAsync(mannschaftId);
    }

    /// <summary>Kontextmenü „Statistik anzeigen“ (#324) — nur durchgereicht, den Wechsel in den Statistik-Reiter
    /// übernimmt <see cref="TurnierdurchfuehrungViewModel"/>.</summary>
    public void MannschaftsStatistikAnzeigen(int mannschaftId) => MannschaftsStatistikAngefordert?.Invoke(this, mannschaftId);

    public event EventHandler<int>? MannschaftsStatistikAngefordert;

    /// <summary>Kontextmenü einer Turnierbaum-Karte „Im Spielplan zeigen“ (#62) — die Gesamtübersicht tritt dafür
    /// zurück.</summary>
    public Task SpielZeigenAsync(int rundeId, int spielId)
    {
        TurnierBaumVm.IstGesamtansicht = false;
        return SpielplanVm.SpielZeigenAsync(rundeId, spielId);
    }

    /// <summary>Kontextmenü einer Turnierbaum-Karte „Ausführlich simulieren“/„Spielverlauf ansehen“ (#62).</summary>
    public void SimulationOeffnen(int rundeId, int spielId, bool nurAnzeigen)
    {
        if (_instanz is null) return;
        AusfuehrlicheSimulationAngefordert?.Invoke(
            this, new VorausgewaehlteSimulation(_instanz.Id, rundeId, spielId, nurAnzeigen));
    }

    private void AktualisiereGruppenFokus()
    {
        int? ziel = SpielplanVm.AusgewaehlteGruppe?.GruppenNummer ?? SpielplanVm.AusgewaehlteSpiel?.GruppeNummer;
        TurnierBaumVm.Tabellen.FokussiereGruppe(ziel);
    }

    private async Task FortschrittAktualisierenAsync()
    {
        if (_instanz is not { } instanz)
        {
            FortschrittAnzeige = null;
            OnPropertyChanged(nameof(FortschrittAnzeige));
            return;
        }

        var fortschritt = await _fortschrittService.FortschrittAbrufenAsync(instanz.Id, SpielplanVm.AusgewaehlteRunde?.Id);
        if (fortschritt.ErzeugtAm is not null) await _protokoll.NamenLadenAsync();
        FortschrittAnzeige = fortschritt.RundenGesamt == 0 ? null : FortschrittText(fortschritt);
        OnPropertyChanged(nameof(FortschrittAnzeige));
    }

    private string FortschrittText(TurnierFortschritt fortschritt)
    {
        var stand =
            $"Runde {Math.Min(fortschritt.RundenAbgeschlossen + 1, fortschritt.RundenGesamt)} von {fortschritt.RundenGesamt} · " +
            $"{fortschritt.SpieleGespielt} / {fortschritt.SpieleGesamt} Spiele gespielt";
        var erzeugt = _protokoll.Zeile("erzeugt", fortschritt.ErzeugtAm, fortschritt.ErzeugtVonNummer);
        return erzeugt.Length == 0 ? stand : $"{stand} · {erzeugt}";
    }

    public bool DarfSimulieren => SpielplanVm.DarfSimulieren;

    // ── IRibbonAware — immer an SpielplanVm delegiert ────────────────────────
    public string RibbonTabTitel => SpielplanVm.RibbonTabTitel;
    public ICommand? NeuBefehl => SpielplanVm.NeuBefehl;
    public ICommand? SpeichernBefehl => SpielplanVm.SpeichernBefehl;
    public ICommand? AbbrechenBefehl => SpielplanVm.AbbrechenBefehl;
    public ICommand? LoeschenBefehl => SpielplanVm.LoeschenBefehl;

    public IReadOnlyList<RibbonGruppe> RibbonZusatzGruppen => SpielplanVm.RibbonZusatzGruppen;

    public bool HatUngespeicherteAenderungen => SpielplanVm.HatUngespeicherteAenderungen;
}
