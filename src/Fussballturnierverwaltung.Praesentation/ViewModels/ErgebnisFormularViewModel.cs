using Fussballturnierverwaltung.Application.Spielplan;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Globalization;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Simulation;
using Fussballturnierverwaltung.Application.Spiele;
using Fussballturnierverwaltung.Application.Spiele.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using System.ComponentModel;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Ergebnis-Leiste des Spielplans (#402, aus <see cref="SpielplanViewModel"/> herausgelöst; seit #391 eine
/// Leiste unter der Spielliste): die Eingabefelder eines Spiels in der Reihenfolge des Spielverlaufs, welche
/// Abschnitte (Verlängerung, Elfmeterschießen, Losentscheid) dazu sichtbar sind, und die daraus entstehende Eingabe.
/// Kommt ohne Dienste aus — Laden und Speichern bleiben beim Spielplan.</summary>
public partial class ErgebnisFormularViewModel : ObservableObject
{
    // Felder, deren Änderung die Entscheidung und die sichtbaren Abschnitte neu ableitet.
    private static readonly HashSet<string> _entscheidungsFelder =
    [
        nameof(HeimToreRegulaer), nameof(AuswaertsToreRegulaer),
        nameof(HeimToreVerlaengerung), nameof(AuswaertsToreVerlaengerung),
        nameof(SilverGoalNachErsterHaelfte), nameof(LosGewinnerHeim),
        nameof(HeimToreWiederholung), nameof(AuswaertsToreWiederholung),
        nameof(HeimToreWiederholungVerlaengerung), nameof(AuswaertsToreWiederholungVerlaengerung),
    ];

    private static readonly HashSet<string> _formFelder =
    [
        .. _entscheidungsFelder,
        nameof(HeimElfmetertore), nameof(AuswaertsElfmetertore),
    ];

    private int _populiertGerade;
    private IReadOnlyList<VerfahrenArt> _erlaubteVerfahren = [];
    private ErgebnisRahmen _rahmen = ErgebnisRahmen.Leer;
    private EntscheidungArt _entscheidungArt = EntscheidungArt.RegulaereSpielzeit;
    // #391: Der Halbzeitstand hat kein Eingabefeld mehr; der gespeicherte wird beim Speichern fortgeschrieben.
    private SpielErgebnis? _gespeichert;
    private bool _isDirty;

    /// <summary>Spiel und Runde, für die das Formular zuletzt befüllt wurde.</summary>
    public int? SpielId { get; private set; }
    public int? RundeId { get; private set; }

    /// <summary>Der Stand des Spiels, den der Nutzer beim Eintragen vor sich hat (#656).</summary>
    public Spielstand? Gesehen { get; private set; }

    public bool IsDirty
    {
        get => _isDirty;
        private set => SetProperty(ref _isDirty, value);
    }

    [ObservableProperty] private string _heimName = "";
    [ObservableProperty] private string _auswaertsName = "";
    [ObservableProperty] private string _spielInfo = "";
    [ObservableProperty] private bool _hatErgebnis;
    [ObservableProperty] private bool _istPlatzhalterSpiel;

    // Die Felder "nach Verlängerung" enthalten den Spielstand inklusive regulärer Spielzeit.
    [ObservableProperty] private string _heimToreRegulaer = "0";
    [ObservableProperty] private string _auswaertsToreRegulaer = "0";
    [ObservableProperty] private string _heimToreVerlaengerung = "";
    [ObservableProperty] private string _auswaertsToreVerlaengerung = "";
    [ObservableProperty] private string _heimElfmetertore = "";
    [ObservableProperty] private string _auswaertsElfmetertore = "";
    // #547: das Wiederholungsspiel, aus Sicht des Heimteams des Spiels; "nach Verlängerung" wie oben inklusive der 90 Minuten.
    [ObservableProperty] private string _heimToreWiederholung = "";
    [ObservableProperty] private string _auswaertsToreWiederholung = "";
    [ObservableProperty] private string _heimToreWiederholungVerlaengerung = "";
    [ObservableProperty] private string _auswaertsToreWiederholungVerlaengerung = "";
    [ObservableProperty] private bool _silverGoalNachErsterHaelfte;
    [ObservableProperty] private bool? _losGewinnerHeim;

    public bool VerlaengerungAktiv => ErgebnisEntscheidung.VerlaengerungAktiv(_rahmen, Tore);
    public bool ElfmeterAktiv => ErgebnisEntscheidung.ElfmeterAktiv(_rahmen, Tore);
    public bool WiederholungAktiv => ErgebnisEntscheidung.WiederholungAktiv(_rahmen, Tore);
    public bool WiederholungVerlaengerungAktiv => ErgebnisEntscheidung.WiederholungVerlaengerungAktiv(_rahmen, Tore);
    public bool SilverGoalWaehlbar => ErgebnisEntscheidung.SilverGoalWaehlbar(_rahmen, Tore);
    public bool LosAktiv => ErgebnisEntscheidung.LosArt(_rahmen, Tore) is not null;

    public string LosUeberschrift => ErgebnisEntscheidung.LosArt(_rahmen, Tore) == EntscheidungArt.Muenzwurf
        ? "MÜNZWURF FÜR"
        : "LOS FIEL AUF";

    /// <summary>Was an der eingegebenen Verlängerung nicht stimmen kann (#391), sonst <c>null</c>.</summary>
    public string? EingabeFehler =>
        ToreUeberDerGrenze() ? Obergrenzen.ToreMeldung :
        ErgebnisEntscheidung.VerlaengerungFehler(_rahmen, Tore) ?? ErgebnisEntscheidung.WiederholungFehler(_rahmen, Tore);

    /// <summary>#862: Nur sichtbare Abschnitte zählen – was nicht gespeichert wird, soll auch nicht sperren.</summary>
    private bool ToreUeberDerGrenze()
    {
        string[] felder =
        [
            HeimToreRegulaer, AuswaertsToreRegulaer,
            .. VerlaengerungAktiv ? [HeimToreVerlaengerung, AuswaertsToreVerlaengerung] : (string[])[],
            .. ElfmeterAktiv ? [HeimElfmetertore, AuswaertsElfmetertore] : (string[])[],
            .. WiederholungAktiv ? [HeimToreWiederholung, AuswaertsToreWiederholung] : (string[])[],
            .. WiederholungVerlaengerungAktiv
                ? [HeimToreWiederholungVerlaengerung, AuswaertsToreWiederholungVerlaengerung] : (string[])[],
        ];
        // double statt ParseInt: Was nicht in int passt, würde sonst als 0 gelten und gespeichert.
        return felder.Any(f => double.TryParse(f, NumberStyles.Integer, CultureInfo.InvariantCulture, out var t)
                               && t > Obergrenzen.TORE);
    }

    /// <summary>Speichern geht nur mit stimmiger Eingabe, vollständigem Wiederholungsspiel (falls fällig) und
    /// — falls fällig — gewähltem Losgewinner.</summary>
    public bool KannSpeichern =>
        !IstPlatzhalterSpiel && EingabeFehler is null
        && (!WiederholungAktiv || ErgebnisEntscheidung.Wiederholung(_rahmen, Tore) is not null)
        && (!LosAktiv || LosGewinnerHeim is not null);

    public bool ZeigtEingabe => !IstPlatzhalterSpiel;
    public bool ZeigtErgebnisHinweis => HatErgebnis && !IsDirty;

    // Die beiden Knöpfe der Los-Zeile schreiben in denselben Wert; ein abgewählter Knopf ändert nichts.
    public bool LosFuerHeim
    {
        get => LosGewinnerHeim == true;
        set { if (value) LosGewinnerHeim = true; }
    }

    public bool LosFuerAuswaerts
    {
        get => LosGewinnerHeim == false;
        set { if (value) LosGewinnerHeim = false; }
    }

    private TorEingabe Tore => new(
        ParseIntNullable(HeimToreRegulaer), ParseIntNullable(AuswaertsToreRegulaer),
        ParseIntNullable(HeimToreVerlaengerung), ParseIntNullable(AuswaertsToreVerlaengerung),
        ParseIntNullable(HeimToreWiederholung), ParseIntNullable(AuswaertsToreWiederholung),
        ParseIntNullable(HeimToreWiederholungVerlaengerung), ParseIntNullable(AuswaertsToreWiederholungVerlaengerung));

    /// <summary>Entscheidungsverfahren des Regelwerks der Runde, in dessen Reihenfolge.</summary>
    public void ErlaubteVerfahrenSetzen(IEnumerable<VerfahrenArt> verfahren)
    {
        _erlaubteVerfahren = verfahren.ToList();
        _rahmen = _rahmen with { ErlaubteVerfahren = _erlaubteVerfahren };
    }

    private static string? Platzhalter(string? name, TurnierRunde? runde, IReadOnlyList<TurnierRunde> alleRunden) =>
        runde is null ? name : PlatzhalterAnzeige.Text(name, runde, alleRunden);

    /// <summary>Zeigt <paramref name="spiel"/> mit seinem Ergebnis, sofern vorhanden.
    /// <paramref name="hinspielTore"/> (aus Sicht des Hinspiels) nur im K.-o.-Rückspiel mit eingetragenem
    /// Hinspiel.</summary>
    public void AusFuellenMit(
        Spiel spiel, TurnierRunde? runde, IReadOnlyList<TurnierRunde> alleRunden, string rundenHinweis, (int Heim, int Auswaerts)? hinspielTore)
    {
        SpielId = spiel.Id;
        RundeId = runde?.Id;
        Gesehen = Spielstand.Von(spiel);
        _gespeichert = spiel.Ergebnis;
        _rahmen = new ErgebnisRahmen(
            BrauchtEntscheidung: runde is not null && HinRueckspielWertung.BrauchtEntscheidung(spiel, runde),
            hinspielTore,
            AuswaertstorRegelAktiv: runde is not null && HinRueckspielWertung.AuswaertstorRegel(spiel, runde),
            _erlaubteVerfahren,
            RemisErlaubt: spiel.EntscheidungsRemisErlaubt);

        _populiertGerade++;
        try
        {
            HeimName = spiel.HeimMannschaft?.Name ?? Platzhalter(spiel.HeimPlatzhalterName, runde, alleRunden) ?? "";
            AuswaertsName = spiel.AuswaertsMannschaft?.Name ?? Platzhalter(spiel.AuswaertsPlatzhalterName, runde, alleRunden) ?? "";
            SpielInfo = (spiel.Spieltag.HasValue
                ? $"Spieltag {spiel.Spieltag} · Spiel #{spiel.Spielnummer}"
                : $"Spiel #{spiel.Spielnummer}") + rundenHinweis;
            HatErgebnis = spiel.Ergebnis is not null;
            IstPlatzhalterSpiel = spiel.HeimMannschaftId is null || spiel.AuswaertsMannschaftId is null;
            ToreUebernehmen(spiel.Ergebnis, spiel.HeimMannschaftId);
        }
        finally
        {
            _populiertGerade--;
        }

        IsDirty = false;
        AbschnitteMelden();
    }

    /// <summary>Die Eingaben gelten als gespeichert bzw. verworfen.</summary>
    public void AenderungenVergessen() => IsDirty = false;

    public ErgebnisErfassenEingabe AlsEingabe()
    {
        int heimRegulaer = ParseInt(HeimToreRegulaer);
        int auswaertsRegulaer = ParseInt(AuswaertsToreRegulaer);
        var (halbzeitHeim, halbzeitAuswaerts) =
            ErgebnisEntscheidung.HalbzeitstandBehalten(_gespeichert, heimRegulaer, auswaertsRegulaer);
        // Nur sichtbare Abschnitte zählen — ein ausgeblendetes Feld behält sonst einen veralteten Wert.
        bool verlaengerung = VerlaengerungAktiv;
        bool elfmeter = ElfmeterAktiv;

        return new(
            heimRegulaer,
            auswaertsRegulaer,
            _entscheidungArt,
            verlaengerung ? ParseIntNullable(HeimToreVerlaengerung) - heimRegulaer : null,
            verlaengerung ? ParseIntNullable(AuswaertsToreVerlaengerung) - auswaertsRegulaer : null,
            elfmeter ? ParseIntNullable(HeimElfmetertore) : null,
            elfmeter ? ParseIntNullable(AuswaertsElfmetertore) : null,
            halbzeitHeim,
            halbzeitAuswaerts,
            LosAktiv ? LosGewinnerHeim : null,
            Wiederholung: ErgebnisEntscheidung.Wiederholung(_rahmen, Tore));
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsDirty) or nameof(HatErgebnis)) OnPropertyChanged(nameof(ZeigtErgebnisHinweis));
        if (_populiertGerade > 0 || e.PropertyName is null) return;

        if (_entscheidungsFelder.Contains(e.PropertyName))
        {
            _entscheidungArt = ErgebnisEntscheidung.Art(
                _rahmen, Tore, SilverGoalNachErsterHaelfte && SilverGoalWaehlbar);
            AbschnitteMelden();
        }

        if (_formFelder.Contains(e.PropertyName))
        {
            IsDirty = true;
            // Elfmetertore leiten nichts neu ab, können aber über der Obergrenze liegen (#862).
            OnPropertyChanged(nameof(EingabeFehler));
            OnPropertyChanged(nameof(KannSpeichern));
        }
    }

    private void ToreUebernehmen(SpielErgebnis? e, int? heimId)
    {
        _entscheidungArt = e?.EntscheidungArt ?? EntscheidungArt.RegulaereSpielzeit;
        HeimToreRegulaer = e?.HeimToreRegulaer.ToString() ?? "";
        AuswaertsToreRegulaer = e?.AuswaertsToreRegulaer.ToString() ?? "";
        HeimToreVerlaengerung = (e?.HeimToreRegulaer + e?.HeimToreVerlaengerung)?.ToString() ?? "";
        AuswaertsToreVerlaengerung = (e?.AuswaertsToreRegulaer + e?.AuswaertsToreVerlaengerung)?.ToString() ?? "";
        HeimElfmetertore = e?.HeimElfmetertore?.ToString() ?? "";
        AuswaertsElfmetertore = e?.AuswaertsElfmetertore?.ToString() ?? "";
        HeimToreWiederholung = e?.HeimToreWiederholung?.ToString() ?? "";
        AuswaertsToreWiederholung = e?.AuswaertsToreWiederholung?.ToString() ?? "";
        HeimToreWiederholungVerlaengerung = (e?.HeimToreWiederholung + e?.HeimToreWiederholungVerlaengerung)?.ToString() ?? "";
        AuswaertsToreWiederholungVerlaengerung =
            (e?.AuswaertsToreWiederholung + e?.AuswaertsToreWiederholungVerlaengerung)?.ToString() ?? "";
        SilverGoalNachErsterHaelfte = e?.EntscheidungArt == EntscheidungArt.SilverGoal;
        LosGewinnerHeim = e?.EntscheidungArt is EntscheidungArt.Losentscheid or EntscheidungArt.Muenzwurf
            ? e.SiegerMannschaftId is { } sieger ? sieger == heimId : null
            : null;
    }

    private void AbschnitteMelden()
    {
        OnPropertyChanged(nameof(VerlaengerungAktiv));
        OnPropertyChanged(nameof(ElfmeterAktiv));
        OnPropertyChanged(nameof(SilverGoalWaehlbar));
        OnPropertyChanged(nameof(WiederholungAktiv));
        OnPropertyChanged(nameof(WiederholungVerlaengerungAktiv));
        OnPropertyChanged(nameof(LosAktiv));
        OnPropertyChanged(nameof(LosUeberschrift));
        OnPropertyChanged(nameof(LosFuerHeim));
        OnPropertyChanged(nameof(LosFuerAuswaerts));
        OnPropertyChanged(nameof(EingabeFehler));
        OnPropertyChanged(nameof(KannSpeichern));
        OnPropertyChanged(nameof(ZeigtEingabe));
    }

    private static int ParseInt(string s) => int.TryParse(s, out var v) ? v : 0;
    private static int? ParseIntNullable(string s) => string.IsNullOrWhiteSpace(s) ? null : int.TryParse(s, out var v) ? v : null;
}
