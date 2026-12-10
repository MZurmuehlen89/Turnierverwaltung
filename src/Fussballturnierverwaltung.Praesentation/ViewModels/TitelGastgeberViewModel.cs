using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Zeile einer Mannschaftsliste im Turnierkopf (Gastgeber #352, Titelverteidiger #577). Ein <c>null</c> aus
/// der ComboBox kommt nur transient (Auswahl vor <c>Loaded</c> gesetzt, siehe WinUi-CLAUDE.md) und wird ignoriert —
/// entfernt wird eine Zeile über ✕.</summary>
public partial class GastgeberZeile : ObservableObject
{
    private MannschaftAuswahl? _mannschaft;
    public MannschaftAuswahl? Mannschaft
    {
        get => _mannschaft;
        set { if (value is not null) SetProperty(ref _mannschaft, value); else OnPropertyChanged(); }
    }
}

/// <summary>Eine Mehrfachauswahl von Mannschaften (Gastgeber, Titelverteidiger): Zeilen mit je einer ComboBox, deren
/// Auswahlliste nach dem Auslosungsfilter des Turniers vorgefiltert ist. Gewählte Mannschaften bleiben immer
/// enthalten, sonst fände die ComboBox ihre Auswahl nicht. Stabile Collection-Instanzen mit inkrementellem Abgleich
/// (WinUI3-Fallstrick #335).</summary>
public sealed class MannschaftsAuswahlListe
{
    private readonly Func<IReadOnlyList<MannschaftAuswahl>> _alleMannschaften;
    private readonly Func<Auslosungsfilter> _filter;
    private readonly Func<bool> _wirdBefuellt;
    private readonly Action _geaendert;

    public ObservableCollection<GastgeberZeile> Zeilen { get; } = [];
    public ObservableCollection<MannschaftAuswahl> Kandidaten { get; } = [];

    public MannschaftsAuswahlListe(
        Func<IReadOnlyList<MannschaftAuswahl>> alleMannschaften, Func<Auslosungsfilter> filter,
        Func<bool> wirdBefuellt, Action geaendert)
    {
        _alleMannschaften = alleMannschaften;
        _filter = filter;
        _wirdBefuellt = wirdBefuellt;
        _geaendert = geaendert;
        Zeilen.CollectionChanged += (_, e) =>
        {
            if (e.NewItems is not null)
                foreach (GastgeberZeile zeile in e.NewItems)
                    zeile.PropertyChanged += (_, _) => AenderungMelden();
            AenderungMelden();
        };
    }

    public void Hinzufuegen() => Zeilen.Add(new GastgeberZeile());

    public void Entfernen(GastgeberZeile zeile) => Zeilen.Remove(zeile);

    private void AenderungMelden()
    {
        _geaendert();
        if (_wirdBefuellt()) return;
        // Eine zuvor nur wegen der Auswahl enthaltene Mannschaft fällt wieder heraus.
        SammlungsAbgleich.Verzoegert(() => Synchronisieren());
    }

    /// <summary>Befüllt die Liste beim Laden eines Turniers: erst die Auswahlliste abgleichen, dann die Zeilen
    /// anlegen — eine Auswahl, die die ComboBox in ihrer Liste nicht findet, schreibt sie als null zurück.</summary>
    public void Setzen(IEnumerable<int> mannschaftIds)
    {
        var gewaehlt = _alleMannschaften().Where(m => mannschaftIds.Contains(m.Id)).ToList();
        Zeilen.Clear();
        Synchronisieren(gewaehlt);
        foreach (var m in gewaehlt)
            Zeilen.Add(new GastgeberZeile { Mannschaft = m });
    }

    /// <summary>Gleicht die Auswahlliste mit dem Auslosungsfilter ab. Gewählte Mannschaften (und optional
    /// <paramref name="zusaetzlich"/>, bevor sie gesetzt werden) bleiben immer enthalten.</summary>
    public void Synchronisieren(IReadOnlyCollection<MannschaftAuswahl>? zusaetzlich = null)
    {
        var gewaehlt = Gewaehlte().ToHashSet();
        if (zusaetzlich is not null) gewaehlt.UnionWith(zusaetzlich);
        var filter = _filter();
        IReadOnlyList<MannschaftAuswahl> soll = _alleMannschaften()
            .Where(m => gewaehlt.Contains(m) || filter.Passt(m))
            .ToList();
        SammlungsAbgleich.TeilfolgeAbgleichen(Kandidaten, soll);
    }

    /// <summary>Nach einer Filteränderung durch den Nutzer: Mannschaften, die nicht mehr zum Filter passen, werden
    /// entfernt (Prävention statt Speicher-Validierung), danach wird die Liste abgeglichen.</summary>
    public void FilterAnwenden()
    {
        var filter = _filter();
        foreach (var zeile in Zeilen.Where(z => z.Mannschaft is not null && !filter.Passt(z.Mannschaft)).ToList())
            Zeilen.Remove(zeile);
        Synchronisieren();
    }

    public List<int> Ids() => Gewaehlte().Select(m => m.Id).Distinct().ToList();

    // Zeilen ohne gewählte Mannschaft zählen nicht.
    public IEnumerable<MannschaftAuswahl> Gewaehlte() => Zeilen.Select(z => z.Mannschaft).OfType<MannschaftAuswahl>();
}

/// <summary>Bereich „Titelverteidiger &amp; Gastgeber“ des Turnierkopfs (#434): Auswahl der Titelverteidiger (#577,
/// Mehrfachauswahl wie die Gastgeber) und der Gastgeber samt Kopfzeile des aufklappbaren Bereichs. Beide
/// Auswahllisten sind nach dem Auslosungsfilter des Turniers vorgefiltert; den Filter reicht
/// <see cref="TurnierkopfViewModel"/> mit jedem Aufruf herein.</summary>
public partial class TitelGastgeberViewModel : ObservableObject
{
    private readonly MannschaftService _mannschaftService;
    private readonly ILogger<TitelGastgeberViewModel> _logger;
    private int _populiertGerade;
    private Auslosungsfilter _filter = Auslosungsfilter.Keiner;

    // Alle Mannschaften nach Name sortiert — Grundlage beider Auswahllisten.
    private IReadOnlyList<MannschaftAuswahl> _alleMannschaften = [];

    /// <summary>Der Nutzer hat die Titelverteidiger oder die Gastgeber geändert — oder ein Filterwechsel hat
    /// eine nicht mehr passende Auswahl abgeräumt.</summary>
    public event Action? Geaendert;

    // Titelverteidiger (#349, ab #577 eine Liste): kommen bei Runden mit einer Topfregel ab „Titelverteidiger +
    // Rangliste“ unabhängig vom Ranglistenplatz in Topf 1. Gastgeber (#352): behalten in Runden mit neutralem
    // Spielort ihren Heimvorteil.
    private readonly MannschaftsAuswahlListe _titelverteidiger;
    private readonly MannschaftsAuswahlListe _gastgeber;

    // Bindungen der Seite (Zeilen und Kandidaten je Liste).
    public ObservableCollection<GastgeberZeile> TitelverteidigerZeilen => _titelverteidiger.Zeilen;
    public ObservableCollection<MannschaftAuswahl> TitelverteidigerKandidaten => _titelverteidiger.Kandidaten;
    public ObservableCollection<GastgeberZeile> GastgeberZeilen => _gastgeber.Zeilen;
    public ObservableCollection<MannschaftAuswahl> GastgeberKandidaten => _gastgeber.Kandidaten;

    [RelayCommand]
    private void TitelverteidigerHinzufuegen() => _titelverteidiger.Hinzufuegen();

    [RelayCommand]
    private void TitelverteidigerEntfernen(GastgeberZeile zeile) => _titelverteidiger.Entfernen(zeile);

    [RelayCommand]
    private void GastgeberHinzufuegen() => _gastgeber.Hinzufuegen();

    [RelayCommand]
    private void GastgeberEntfernen(GastgeberZeile zeile) => _gastgeber.Entfernen(zeile);

    // Die Titelverteidiger kommen erst mit dem Detail des Turniers. Bis dahin (oder wenn das Laden scheiterte) ist die
    // Liste nicht maßgeblich: null heißt „unverändert lassen“, sonst löschte ein Speichern die gespeicherten Einträge.
    private bool _titelverteidigerVollstaendig;

    public List<int>? TitelverteidigerIds() => _titelverteidigerVollstaendig ? _titelverteidiger.Ids() : null;
    public List<int> GastgeberIds() => _gastgeber.Ids();

    /// <summary>Befüllt die Titelverteidiger beim Laden eines Turniers; meldet keine Änderung.</summary>
    public void TitelverteidigerSetzen(Auslosungsfilter filter, IEnumerable<int> mannschaftIds, bool vollstaendig = false)
    {
        _titelverteidigerVollstaendig = vollstaendig;
        Befuellen(filter, () => _titelverteidiger.Setzen(mannschaftIds));
    }

    /// <summary>Befüllt die Gastgeber beim Laden eines Turniers; meldet keine Änderung.</summary>
    public void GastgeberSetzen(Auslosungsfilter filter, IEnumerable<int> mannschaftIds) =>
        Befuellen(filter, () => _gastgeber.Setzen(mannschaftIds));

    private void Befuellen(Auslosungsfilter filter, Action befuellen)
    {
        _filter = filter;
        _populiertGerade++;
        try { befuellen(); }
        finally { _populiertGerade--; }
    }

    // ── Aufklappbarer Bereich (Issue #399) ────────────────────────────────────
    [ObservableProperty] private bool _offen;

    public AbschnittKopf Kopf => AbschnittKopf.Aus("TITELVERTEIDIGER & GASTGEBER",
    [
        KopfTeil("Titelverteidiger", _titelverteidiger),
        KopfTeil("Gastgeber", _gastgeber)
    ]);

    // Bis zu drei Einträge stehen mit Namen in der Kopfzeile, darüber nur ihre Anzahl.
    private static string? KopfTeil(string titel, MannschaftsAuswahlListe liste)
    {
        var mannschaften = liste.Gewaehlte().Distinct().ToList();
        return mannschaften.Count switch
        {
            0    => null,
            <= 3 => $"{titel}: {string.Join(", ", mannschaften.Select(m => m.Name))}",
            _    => $"{titel}: {mannschaften.Count}"
        };
    }

    /// <summary>Die Titelverteidiger eines neuen Turniers sind vollständig: es gibt noch keine gespeicherten.</summary>
    public void NeuesTurnier() => _titelverteidigerVollstaendig = true;

    public void AufklappzustandSetzen() => Offen = TitelverteidigerZeilen.Count > 0 || GastgeberZeilen.Count > 0;

    public TitelGastgeberViewModel(MannschaftService mannschaftService, ILogger<TitelGastgeberViewModel> logger)
    {
        _mannschaftService = mannschaftService;
        _logger = logger;
        _titelverteidiger = NeueListe();
        _gastgeber = NeueListe();
    }

    private MannschaftsAuswahlListe NeueListe() =>
        new(() => _alleMannschaften, () => _filter, () => _populiertGerade > 0, ListeGeaendert);

    private void ListeGeaendert()
    {
        OnPropertyChanged(nameof(Kopf));
        if (_populiertGerade == 0) Geaendert?.Invoke();
    }

    /// <summary>Kandidaten für „Gastgeber“ und „Titelverteidiger“. Eigener Vorgang im Ablaufprotokoll (#419):
    /// der Anteil der Mannschaftsabfrage am Öffnen der Seite ist nur so vom Rest der Stammdaten zu trennen.</summary>
    public async Task LadenAsync()
    {
        IReadOnlyList<MannschaftAuswahl> mannschaften;
        using (_logger.Vorgang("Turnierkopf: Mannschaften für Gastgeber/Titelverteidiger abfragen"))
            mannschaften = await _mannschaftService.AlleAlsAuswahlAbrufenAsync();
        _alleMannschaften = mannschaften.OrderBy(m => m.Name).ToList();
        _gastgeber.Synchronisieren();
        _titelverteidiger.Synchronisieren();
    }

    /// <summary>Der Nutzer hat den Auslosungsfilter geändert: nicht mehr passende Auswahl abräumen, beide
    /// Auswahllisten abgleichen.</summary>
    public void FilterAnwenden(Auslosungsfilter filter)
    {
        _filter = filter;
        _titelverteidiger.FilterAnwenden();
        _gastgeber.FilterAnwenden();
    }
}
