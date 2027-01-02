using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Praesentation.Helpers;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Eine Verband-Quoten-Zeile im Turnierkopf (Issue #161/#154, hier #297) — lokaler UI-Zustand
/// zwischen Laden und Speichern, analog WPF-Original <c>VerbandsQuoteZeile</c>.</summary>
public partial class VerbandsQuoteZeile : ObservableObject
{
    [ObservableProperty] private Verband? _verband;
    [ObservableProperty] private int _anzahl = 1;

    /// <summary>Gastquote (#373): fremder Verband trotz Verbandsfilter, die Anzahl ist eine Höchstzahl. Setzt
    /// <see cref="TurnierQuotenViewModel"/> nach der Regel des Elternteils.</summary>
    [ObservableProperty] private bool _istGast;

    /// <summary>Prüffehler dieser Zeile für die Feldmarkierung (#595); setzt <see cref="TurnierQuotenViewModel"/>.</summary>
    public IReadOnlyList<Feldfehler> Meldungen { get; private set => SetProperty(ref field, value); } = [];

    // Unverändert nicht neu setzen: die Prüfung läuft bei jedem Tastendruck im Formular.
    public void MeldungenSetzen(IReadOnlyList<Feldfehler> meldungen)
    {
        if (!meldungen.SequenceEqual(Meldungen)) Meldungen = meldungen;
    }
}

/// <summary>Quoten-Bereich des Turnierkopfs (#434): Verband- und Landes-Quoten einer gespeicherten
/// Turnierinstanz samt Kopfzeile des aufklappbaren Bereichs. Ob die beiden Quotenarten sichtbar sind, hängt am
/// Formularzustand und am Auslosungsfilter — das teilt <see cref="TurnierkopfViewModel"/> über
/// <see cref="SichtbarkeitSetzen"/> mit.</summary>
public partial class TurnierQuotenViewModel : ObservableObject
{
    private readonly VerbandsQuoteService _verbandsQuoteService;
    private readonly VerbandsQuoteValidator _verbandsQuoteValidator;
    private readonly LandesQuoteService _landesQuoteService;
    private readonly LandesQuoteValidator _landesQuoteValidator;

    /// <summary>Der Nutzer hat eine Quoten-Zeile hinzugefügt, entfernt oder geändert. Laden und Leeren melden
    /// nichts.</summary>
    public event Action? Geaendert;

    private Func<int, bool> _istGastverband = _ => false;
    private bool _befuelltGerade;

    // Läuft der Abgleich der Landes-Auswahl, lösen seine eigenen Änderungen keinen weiteren aus.
    private bool _landesAbgleichLaeuft;

    // ── Verband-Quoten (Issue #161/#154, hier #297) ──────────────────────────
    public ObservableCollection<VerbandsQuoteZeile> VerbandsQuotenZeilen { get; } = [];
    public IReadOnlyList<Verband> AlleVerbaende { get; private set => SetProperty(ref field, value); } = [];
    public bool VerbandsQuotenSichtbar { get; private set => SetProperty(ref field, value); }

    [RelayCommand]
    private void VerbandsQuoteHinzufuegen() => VerbandsQuotenZeilen.Add(new VerbandsQuoteZeile());

    [RelayCommand]
    private void VerbandsQuoteEntfernen(VerbandsQuoteZeile zeile) => VerbandsQuotenZeilen.Remove(zeile);

    // ── Gastquoten (#373) ─────────────────────────────────────────────────────
    public bool HatGastquoten => VerbandsQuotenZeilen.Any(z => z.IstGast);

    public IReadOnlySet<int> Gastverbaende =>
        VerbandsQuotenZeilen.Where(z => z.IstGast).Select(z => z.Verband!.Id).ToHashSet();

    /// <summary>Welcher Verband ein Gastverband ist, weiß der Auslosungsfilter des Elternteils.</summary>
    public void GastregelSetzen(Func<int, bool> istGastverband)
    {
        _istGastverband = istGastverband;
        GaesteKennzeichnen();
    }

    /// <summary>Nach einer Änderung des Filters oder einer Zeile.</summary>
    public void GaesteKennzeichnen()
    {
        foreach (var zeile in VerbandsQuotenZeilen)
            zeile.IstGast = zeile.Verband is { } verband && _istGastverband(verband.Id);
        OnPropertyChanged(nameof(HatGastquoten));
    }

    // ── Landes-Quoten (Issue #189) ────────────────────────────────────────────
    public ObservableCollection<LandesQuoteZeile> LandesQuotenZeilen { get; } = [];
    public IReadOnlyList<Land> AlleLaender { get; private set => SetProperty(ref field, value); } = [];
    public bool LandesQuotenSichtbar { get; private set => SetProperty(ref field, value); }

    [RelayCommand]
    private void LandesQuoteHinzufuegen()
    {
        LandesQuotenZeilen.Add(new LandesQuoteZeile());
        LandesAuswahlAbgleichen(null);
    }

    [RelayCommand]
    private void LandesQuoteEntfernen(LandesQuoteZeile zeile)
    {
        LandesQuotenZeilen.Remove(zeile);
        LandesAuswahlAbgleichen(null);
    }

    // ── Eingangskapazität der ersten Runde ────────────────────────────────────
    // Obergrenze für die Summe je Quotenart; ohne Runden gibt es keine.
    public int? ErsteRundeEingang { get; private set => SetProperty(ref field, value); }

    public bool KapazitaetsHinweisSichtbar => ErsteRundeEingang.HasValue;

    // Freie Plätze (#572): Eingang der ersten Runde ohne die Summe der Quoten; ohne Runden kein Hinweis.
    public string? VerbandsFreiePlaetze => FreiePlaetze(VerbandsQuotenEingaben().Sum(q => q.Anzahl));
    public string? LandesFreiePlaetze => FreiePlaetze(LandesQuotenEingaben().Sum(q => q.Anzahl));

    private string? FreiePlaetze(int summe) => ErsteRundeEingang is { } eingang
        ? (eingang - summe == 1 ? "1 freier Platz" : $"{eingang - summe} freie Plätze")
        : null;

    // ── Aufklappbarer Bereich (Issue #399) ────────────────────────────────────
    [ObservableProperty] private bool _offen;

    public bool Sichtbar => VerbandsQuotenSichtbar || LandesQuotenSichtbar;

    public AbschnittKopf Kopf => AbschnittKopf.Aus("QUOTEN",
    [
        VerbandsQuotenSichtbar ? KopfTeil("Verband", VerbandsQuotenEingaben().Select(q => q.Anzahl).ToList()) : null,
        LandesQuotenSichtbar ? KopfTeil("Land", LandesQuotenEingaben().Select(q => q.Anzahl).ToList()) : null
    ]);

    private static string? KopfTeil(string quotenart, IReadOnlyList<int> anzahlen) =>
        anzahlen.Count > 0 ? $"{quotenart}: {anzahlen.Count} (Summe {anzahlen.Sum()})" : null;

    public TurnierQuotenViewModel(
        VerbandsQuoteService verbandsQuoteService, VerbandsQuoteValidator verbandsQuoteValidator,
        LandesQuoteService landesQuoteService, LandesQuoteValidator landesQuoteValidator)
    {
        _verbandsQuoteService = verbandsQuoteService;
        _verbandsQuoteValidator = verbandsQuoteValidator;
        _landesQuoteService = landesQuoteService;
        _landesQuoteValidator = landesQuoteValidator;
        Beobachten(VerbandsQuotenZeilen);
        Beobachten(LandesQuotenZeilen, OnLandesZeileGeaendert);
    }

    public void StammdatenSetzen(IReadOnlyList<Verband> verbaende, IReadOnlyList<Land> laender)
    {
        AlleVerbaende = verbaende;
        AlleLaender = laender;
        LandesAuswahlAbgleichen(null);
    }

    public void SichtbarkeitSetzen(bool verbandsQuoten, bool landesQuoten)
    {
        VerbandsQuotenSichtbar = verbandsQuoten;
        LandesQuotenSichtbar = landesQuoten;
    }

    public void AufklappzustandSetzen() => Offen = VerbandsQuotenZeilen.Count > 0 || LandesQuotenZeilen.Count > 0;

    public void Leeren()
    {
        Befuellen(VerbandsQuotenZeilen, []);
        Befuellen(LandesQuotenZeilen, []);
        ErsteRundeEingang = null;
    }

    public async Task LadenAsync(int turnierInstanzId, int? ersteRundeEingang)
    {
        ErsteRundeEingang = ersteRundeEingang;
        var verbandsQuoten = await _verbandsQuoteService.AlleNachTurnierInstanzIdAsync(turnierInstanzId);
        Befuellen(VerbandsQuotenZeilen,
            verbandsQuoten.Select(q => new VerbandsQuoteZeile { Verband = q.Verband, Anzahl = q.Anzahl }));
        var landesQuoten = await _landesQuoteService.AlleNachTurnierInstanzIdAsync(turnierInstanzId);
        // Das Land aus AlleLaender (mit Rangliste), damit Spielklassen und Auswahllisten dieselbe Instanz sehen.
        Befuellen(LandesQuotenZeilen, landesQuoten.Select(q =>
        {
            var zeile = new LandesQuoteZeile();
            zeile.Uebernehmen(
                AlleLaender.FirstOrDefault(l => l.Id == q.LandId) ?? q.Land, q.Spielklasse, q.AbPlatz, q.Anzahl, q.Pokalsieger);
            return zeile;
        }));
        LandesAuswahlAbgleichen(null);
    }

    /// <summary>Prüft die Zeilen (Live-Prüfung, #595), gibt jeder Zeile ihre Meldungen und liefert alle für die
    /// Meldungsleiste. Zeilen ohne Verband bzw. Land zählen nicht und bekommen keine.</summary>
    public IReadOnlyList<Feldfehler> MeldungenAktualisieren()
    {
        var verbandsMeldungen = _verbandsQuoteValidator.Validieren(VerbandsQuotenEingaben(), ErsteRundeEingang).Meldungen;
        var landesMeldungen = _landesQuoteValidator.Validieren(LandesQuotenEingaben(), AlleLaender, ErsteRundeEingang).Meldungen;
        return
        [
            .. ZeilenZuordnen(VerbandsQuotenZeilen.Where(z => z.Verband is not null).ToList(), verbandsMeldungen,
                z => z.Meldungen, (z, m) => z.MeldungenSetzen(m)),
            .. ZeilenZuordnen(LandesQuotenZeilen.Where(z => z.AlsEingabe() is not null).ToList(), landesMeldungen,
                z => z.Meldungen, (z, m) => z.MeldungenSetzen(m)),
        ];
    }

    /// <summary>Feldfehler.Zeile zählt in der Liste der Eingaben – dieselbe Reihenfolge wie die gezählten Zeilen. Liefert
    /// die Meldungen mit den Instanzen, die die Zeilen danach halten: Eine Zeile behält unveränderte Meldungen, und der
    /// Sprung aus der Meldungsleiste findet das Feld über die Referenz (Feldmarkierung.Anspringen).</summary>
    private static IEnumerable<Feldfehler> ZeilenZuordnen<TZeile>(
        IReadOnlyList<TZeile> zeilen, IReadOnlyList<Feldfehler> meldungen,
        Func<TZeile, IReadOnlyList<Feldfehler>> lesen, Action<TZeile, IReadOnlyList<Feldfehler>> setzen)
    {
        for (int i = 0; i < zeilen.Count; i++)
            setzen(zeilen[i], [.. meldungen.Where(m => m.Zeile == i)]);
        return meldungen.Select(m => m.Zeile is int zeile && zeile < zeilen.Count
            ? lesen(zeilen[zeile]).First(gehalten => gehalten == m)
            : m);
    }

    /// <summary>Wandelt die Zeilen in Eingaben um und prüft sie; wirft <see cref="ValidationException"/>, bevor
    /// irgendetwas gespeichert ist.</summary>
    public TurnierQuotenEingaben GepruefteEingaben()
    {
        var eingaben = new TurnierQuotenEingaben(VerbandsQuotenEingaben(), LandesQuotenEingaben(), ErsteRundeEingang);
        ValidationException.WerfenWennUngueltig(
            _verbandsQuoteValidator.Validieren(eingaben.VerbandsQuoten, eingaben.EingangsKapazitaet));
        ValidationException.WerfenWennUngueltig(
            _landesQuoteValidator.Validieren(eingaben.LandesQuoten, AlleLaender, eingaben.EingangsKapazitaet));
        return eingaben;
    }

    // Zeilen ohne gewählten Verband bzw. ohne gewähltes Land zählen nicht und werden nicht gespeichert.
    private List<VerbandsQuoteZeileEingabe> VerbandsQuotenEingaben() => VerbandsQuotenZeilen
        .Where(z => z.Verband is not null)
        .Select(z => new VerbandsQuoteZeileEingabe(z.Verband!.Id, z.Anzahl))
        .ToList();

    private List<LandesQuoteZeileEingabe> LandesQuotenEingaben() => AndereEingaben(null);

    private List<LandesQuoteZeileEingabe> AndereEingaben(LandesQuoteZeile? ausser) => LandesQuotenZeilen
        .Where(z => z != ausser)
        .Select(z => z.AlsEingabe())
        .OfType<LandesQuoteZeileEingabe>()
        .ToList();

    // ── Landes-Auswahl (#572) ─────────────────────────────────────────────────

    /// <summary>Land oder Spielklasse einer Zeile geändert: die übrigen Zeilen bieten danach andere Länder bzw.
    /// „ganzes Land“ an. Läuft verzögert, denn die Änderung kommt aus dem SelectionChanged einer ComboBox (#335).</summary>
    private void OnLandesZeileGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (_befuelltGerade || _landesAbgleichLaeuft || sender is not LandesQuoteZeile zeile)
            return;
        if (e.PropertyName == nameof(LandesQuoteZeile.Land))
            SammlungsAbgleich.Verzoegert(() => LandesAuswahlAbgleichen(zeile));
        else if (e.PropertyName == nameof(LandesQuoteZeile.Spielklasse))
            SammlungsAbgleich.Verzoegert(() =>
            {
                zeile.StartplatzVorschlagen(AndereEingaben(zeile));
                LandesAuswahlAbgleichen(null);
            });
    }

    /// <summary>Gleicht alle Zeilen an; die Zeile mit neuem Land zuerst, damit die übrigen ihre neue Spielklasse sehen.</summary>
    private void LandesAuswahlAbgleichen(LandesQuoteZeile? landGewechselt)
    {
        _landesAbgleichLaeuft = true;
        try
        {
            landGewechselt?.AuswahlAbgleichen(AlleLaender, AndereEingaben(landGewechselt), landGewechselt: true);
            foreach (var zeile in LandesQuotenZeilen.Where(z => z != landGewechselt))
                zeile.AuswahlAbgleichen(AlleLaender, AndereEingaben(zeile), landGewechselt: false);
        }
        finally
        {
            _landesAbgleichLaeuft = false;
        }
    }

    /// <summary>Änderungen an der Zeilenliste (Zeile dazu oder weg, Wert einer Zeile) frischen die Kopfzeile auf
    /// und werden als Nutzeränderung gemeldet.</summary>
    private void Beobachten<TZeile>(ObservableCollection<TZeile> liste, PropertyChangedEventHandler? zusaetzlich = null)
        where TZeile : INotifyPropertyChanged
    {
        liste.CollectionChanged += (_, e) =>
        {
            if (e.NewItems is not null)
                foreach (INotifyPropertyChanged zeile in e.NewItems)
                {
                    zeile.PropertyChanged += OnZeileGeaendert;
                    if (zusaetzlich is not null) zeile.PropertyChanged += zusaetzlich;
                }
            ZeilenAenderungMelden();
        };
    }

    /// <summary>Ersetzt den Inhalt einer Zeilenliste beim Laden oder Leeren; die Kopfzeile frischt auf, eine
    /// Nutzeränderung wird nicht gemeldet.</summary>
    private void Befuellen<TZeile>(ObservableCollection<TZeile> liste, IEnumerable<TZeile> zeilen)
    {
        _befuelltGerade = true;
        try
        {
            liste.Clear();
            foreach (var zeile in zeilen) liste.Add(zeile);
        }
        finally
        {
            _befuelltGerade = false;
        }
    }

    // Meldungen und Gast-Kennzeichen einer Zeile sind keine Nutzeränderung – sie entstehen erst aus ihr.
    private void OnZeileGeaendert(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(VerbandsQuoteZeile.Meldungen) or nameof(VerbandsQuoteZeile.IstGast)))
            ZeilenAenderungMelden();
    }

    private void ZeilenAenderungMelden()
    {
        GaesteKennzeichnen();
        OnPropertyChanged(nameof(Kopf));
        OnPropertyChanged(nameof(VerbandsFreiePlaetze));
        OnPropertyChanged(nameof(LandesFreiePlaetze));
        if (_befuelltGerade) return;
        Geaendert?.Invoke();
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        switch (e.PropertyName)
        {
            case nameof(VerbandsQuotenSichtbar) or nameof(LandesQuotenSichtbar):
                OnPropertyChanged(nameof(Sichtbar));
                OnPropertyChanged(nameof(Kopf));
                break;
            case nameof(ErsteRundeEingang):
                OnPropertyChanged(nameof(KapazitaetsHinweisSichtbar));
                OnPropertyChanged(nameof(VerbandsFreiePlaetze));
                OnPropertyChanged(nameof(LandesFreiePlaetze));
                break;
        }
    }
}
