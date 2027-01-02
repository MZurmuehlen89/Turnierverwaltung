using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Diagnose;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Anzeige;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Fussballturnierverwaltung.Praesentation.Navigation;
using Fussballturnierverwaltung.Praesentation.Ribbon;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>"Turnierkopf"-Tab von <see cref="TurnierlisteViewModel"/> (Issue #297) — Basisdaten,
/// Standard-Regelwerk, Status und die Befehle Neu/Speichern/Abbrechen/Löschen einer
/// <see cref="TurnierInstanz"/> (Vorlage- oder Turnier-Status identisch behandelt). Auslosungsfilter,
/// Titelverteidiger/Gastgeber, Quoten und die Statusauswahl liegen in den Kind-ViewModels <see cref="Filter"/>,
/// <see cref="TitelGastgeber"/>, <see cref="Quoten"/> (#434) und <see cref="Status"/> (#448); dieses ViewModel
/// befüllt sie, hört auf ihre Änderungen und entscheidet, was aus einem Filterwechsel folgt. Runden/Übergangsregeln/Vorbelegung liegen
/// in den separaten Tabs, die Instanzliste samt Status-Filter in <see cref="TurnierTabKoordinator"/>.</summary>
public partial class TurnierkopfViewModel : ViewModelBase, IRibbonAware, IHatUngespeicherteAenderungen
{
    private readonly TurnierInstanzService _service;
    private readonly TurnierkopfSpeicherung _speicherung;
    private readonly TurnierValidator _validator;
    private readonly IDialogService _dialogService;
    private readonly RegelwerkService _regelwerkService;
    private readonly TurnierKlonService _klonService;
    private readonly IAktuellerBenutzer _benutzer;
    private readonly ILogger<TurnierkopfViewModel> _logger;
    private int _populiertGerade;
    private readonly Eingabesperre _sperre;

    private static readonly RegelwerkOption _keinStandardRegelwerk = new("— Kein Standard —", null);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoeschenCommand))]
    private TurnierInstanz? _aktuelleInstanz;

    // ── Eingabesperre (#856) ──────────────────────────────────────────────────
    // Abschnitte: Speichern → Liste → Turnierkopf

    public bool EingabeGesperrt => _sperre.IstGesperrt;
    public bool EingabeFrei => !EingabeGesperrt;

    public IDisposable EingabeSperren() => _sperre.Sperren();

    private void SperreMelden()
    {
        OnPropertyChanged(nameof(EingabeGesperrt));
        OnPropertyChanged(nameof(EingabeFrei));
    }

    // ── Formular-Zustand ──────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SpeichernCommand))]
    [NotifyCanExecuteChangedFor(nameof(AbbrechenCommand))]
    [NotifyCanExecuteChangedFor(nameof(LoeschenCommand))]
    [NotifyPropertyChangedFor(nameof(ZeigtAuswahlHinweis))]
    private bool _formularAktiv;

    // Halb geladen wäre das Formular speicherbar und löschte dabei, was fehlt (#835).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZeigtAuswahlHinweis))]
    private bool _istLadenGescheitert;

    /// <summary>„Turnier auswählen …“ — nicht, wenn das gewählte Turnier nur nicht geladen werden konnte.</summary>
    public bool ZeigtAuswahlHinweis => !FormularAktiv && !IstLadenGescheitert;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SpeichernCommand))]
    [NotifyCanExecuteChangedFor(nameof(AbbrechenCommand))]
    private bool _isDirty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoeschenCommand))]
    private bool _istNeuModus;

    [ObservableProperty] private string? _fehlermeldung;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatFormularFehler))]
    [NotifyCanExecuteChangedFor(nameof(SpeichernCommand))]
    private IReadOnlyList<Feldfehler> _formularFehler = [];

    public bool HatFormularFehler => FormularFehler.Count > 0;

    // ── Basisdaten ────────────────────────────────────────────────────────────
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private string _beschreibung = "";
    [ObservableProperty] private string _variante = "";
    [ObservableProperty] private string _saisonOderJahr = "";
    [ObservableProperty] private string _zielMannschaftsanzahl = "";
    [ObservableProperty] private TurnierKategorie _kategorie = TurnierKategorie.Benutzerdefiniert;
    [ObservableProperty] private string _startdatum = "";
    [ObservableProperty] private string _enddatum = "";
    [ObservableProperty] private byte[]? _logoDaten;

    public IEnumerable<TurnierKategorie> KategorieOptionen => TurnierTexte.KategorieReihenfolge;

    // ── Auslosungsfilter (Verband/Land/Mannschaftsart) ───────────────────────
    public AuslosungsfilterViewModel Filter { get; }

    // ── Standard-Regelwerk ────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StandardRegelwerkOptionen))]
    private ObservableCollection<Regelwerk> _regelwerke = [];

    [ObservableProperty] private RegelwerkOption _standardRegelwerk = _keinStandardRegelwerk;

    // ── Dynamische Teamstärke (#359) ──────────────────────────────────────────
    [ObservableProperty] private bool _dynamischeTeamstaerke;

    /// <summary>Alle Benutzer dürfen das Turnier ansehen, auch ohne Zuordnung (#659).</summary>
    [ObservableProperty] private bool _fuerAlleSichtbar;

    /// <summary>#624: Hat eine K.-o.-Runde des Turniers kein eigenes Regelwerk, gilt der Standard für sie – dann nur
    /// Regelwerke mit Entscheidungsverfahren, und „Kein Standard“ entfällt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StandardRegelwerkOptionen))]
    private bool _standardBrauchtVerfahren;

    public IReadOnlyList<RegelwerkOption> StandardRegelwerkOptionen =>
    [
        .. StandardBrauchtVerfahren ? (IEnumerable<RegelwerkOption>)[] : [_keinStandardRegelwerk],
        .. Regelwerke.Where(r => !StandardBrauchtVerfahren || KoRegelwerk.HatVerfahren(r))
                     .Select(r => new RegelwerkOption(r.Name, r))
    ];

    // ── Titelverteidiger & Gastgeber (Issue #349/#352) ───────────────────────
    public TitelGastgeberViewModel TitelGastgeber { get; }

    // Feuert auch, wenn ein Turnier geladen wird: die Sichtbarkeit der Quoten folgt dem Filter immer, alles
    // Weitere nur einer Änderung durch den Nutzer.
    private void OnFilterGeaendert()
    {
        QuotenSichtbarkeitMelden();
        if (_populiertGerade > 0) return;
        AenderungMerken();
        SammlungsAbgleich.Verzoegert(TitelGastgeberFilterAnwenden);
    }

    // Eine Gastquote lässt Gastgeber und Titelverteidiger ihres Verbands zu; entfällt sie, entfallen diese (#373).
    private void OnQuotenGeaendert()
    {
        AenderungMerken();
        SammlungsAbgleich.Verzoegert(TitelGastgeberFilterAnwenden);
    }

    // Der Filter wird erst beim Ausführen gelesen — bis der verzögerte Abgleich läuft, kann er sich noch ändern.
    private void TitelGastgeberFilterAnwenden() => TitelGastgeber.FilterAnwenden(TitelGastgeberFilter);

    private Auslosungsfilter TitelGastgeberFilter => Filter.Wert with { Gastverbaende = Quoten.Gastverbaende };

    // ── Status-Anzeige/-Auswahl ───────────────────────────────────────────────
    public TurnierStatusViewModel Status { get; }

    /// <summary>Vom Composite gesetzt: der Status, mit dem "Neu" das Formular vorbelegt — er folgt dem
    /// Turniere/Vorlagen-Umschalter der Liste, sonst entstünde in der Vorlagen-Ansicht ein Turnier, das dort
    /// nach dem Speichern gar nicht auftaucht (#382).</summary>
    public TurnierStatus StatusFuerNeueInstanz { get; set; } = TurnierStatus.Geplant;

    /// <summary>Bei einem bestehenden Turnier: Weicht die Wahl vom gespeicherten Status ab (#859)?</summary>
    public bool StatusGeaendert => !IstNeuModus && AktuelleInstanz is { } instanz && Status.Wert != instanz.Status;

    /// <summary>Vom Composite gesetzte Rückfrage vor "Neu" und "Aus Vorlage erstellen" — der folgende Reload
    /// aller Reiter verwirft eine begonnene Vorbelegung und ungespeicherte Änderungen in Kopf und Runden (#820), und
    /// nach der Aktion lässt sich das nicht mehr ablehnen. "Speichern" fragt über <see cref="VorSpeichernBestaetigen"/>.
    /// "Löschen" fragt nicht zusätzlich: seine eigene Rückfrage nennt bereits, dass alles zum Turnier Gehörende
    /// verloren geht.</summary>
    public Func<Task<bool>>? VorAenderungBestaetigen { get; set; }

    /// <summary>Vom Composite gesetzte Rückfrage vor "Speichern": Die Runden des Turniers bleiben dabei stehen, verloren
    /// geht nur eine begonnene Vorbelegung (#820).</summary>
    public Func<Task<bool>>? VorSpeichernBestaetigen { get; set; }

    private Task<bool> AenderungBestaetigtAsync() => VorAenderungBestaetigen?.Invoke() ?? Task.FromResult(true);

    /// <summary>Reiht die Aktionen dieses Reiters (Speichern, Löschen, Abbrechen) hinter einen
    /// Turnierwechsel ein und umgekehrt — über den vom <see cref="TurnierlisteViewModel"/> gesetzten gemeinsamen
    /// Schutz (#416). Nicht wiedereintrittsfähig: <see cref="InstanzSetzenAsync"/> läuft bereits unter dem
    /// Schutz, und <see cref="InstanzGeaendert"/> betritt ihn als Fire-and-Forget selbst — innerhalb einer
    /// geschützten Aktion nur auslösen, nie abwarten.</summary>
    public DbContextReentrancySchutz DbContextSchutz { get; set; } = new();

    // ── Quoten (Issue #161/#154/#189, hier #297) ─────────────────────────────
    public TurnierQuotenViewModel Quoten { get; }

    // "Verband" ist ausschließlich die Kontinentalebene — mit Länderfilter gehören alle zugelassenen Teams zu einem
    // Land, eine Verband-Quote kann dann nie etwas Sinnvolles ausdrücken (Issue #154). Mit Verbandsfilter drückt sie
    // dagegen Gäste aus (#373, Gastregel). Nur für bereits gespeicherte Instanzen sichtbar (Quoten brauchen eine Id).
    private bool VerbandsQuotenSichtbar => FormularAktiv && !IstNeuModus && Filter.Wert.LandId is null;

    // Landesquote ist unabhängig vom Verbandsfilter sichtbar (orthogonal zur Verband-Quote, nicht
    // exklusiv) — reales Vorbild Klub-WM hat Konföderations-Slots (Verband-Quote) UND eine Landes-Quote
    // ("max. 2 Vereine pro Land") gleichzeitig aktiv, ohne dass ein Verbandsfilter das ausschließt.
    // Nur für Vereinswettbewerbe sinnvoll (bei Nationalmannschaften ist "max. 1 Team/Land" ohnehin
    // trivial) und nur für bereits gespeicherte Instanzen (Quoten brauchen eine Id).
    private bool LandesQuotenSichtbar => FormularAktiv && !IstNeuModus
        && Filter.Wert.Art == MannschaftsartFilter.Verein;

    private void QuotenSichtbarkeitMelden()
    {
        Quoten.SichtbarkeitSetzen(VerbandsQuotenSichtbar, LandesQuotenSichtbar);
        Quoten.GaesteKennzeichnen();
    }

    // ── Aufklappbare Bereiche (Issue #399) ────────────────────────────────────
    // Titelverteidiger + Gastgeber und die Quoten sind selten genutzt und liegen deshalb in aufklappbaren
    // Bereichen. Aufgeklappt wird beim Turnierwechsel, wenn der Bereich Werte enthält; danach bleibt der
    // Zustand dem Nutzer überlassen (Speichern/Abbrechen laden dasselbe Turnier neu und klappen nichts um).
    private void AufklappzustandSetzen()
    {
        TitelGastgeber.AufklappzustandSetzen();
        Quoten.AufklappzustandSetzen();
    }

    private static readonly HashSet<string> _formFelder =
    [
        nameof(Name), nameof(Beschreibung), nameof(Variante), nameof(SaisonOderJahr), nameof(ZielMannschaftsanzahl),
        nameof(Kategorie), nameof(Startdatum), nameof(Enddatum), nameof(LogoDaten), nameof(StandardRegelwerk),
        nameof(DynamischeTeamstaerke), nameof(FuerAlleSichtbar)
    ];

    /// <summary>Feuert nach erfolgreichem Speichern (mit der neuen/aktualisierten Instanz)
    /// oder Löschen (mit null) — der Composite lädt daraufhin die geteilte Instanzliste neu.</summary>
    public event Action<TurnierInstanz?>? InstanzGeaendert;

    // ── IRibbonAware ──────────────────────────────────────────────────────────
    public string RibbonTabTitel => "Turnierkopf";
    public ICommand? NeuBefehl => DarfVerwalten ? NeuCommand : null;
    public ICommand? SpeichernBefehl => DarfBearbeiten ? SpeichernCommand : null;
    public ICommand? AbbrechenBefehl => DarfBearbeiten ? AbbrechenCommand : null;
    public ICommand? LoeschenBefehl => DarfVerwalten ? LoeschenCommand : null;

    // ── Rechte (#659) ─────────────────────────────────────────────────────────

    /// <summary>Anlegen, klonen, löschen und alles rund um Vorlagen.</summary>
    public bool DarfVerwalten => _benutzer.Aktuell.DarfIrgendwo(Berechtigung.TurniereVerwalten);

    /// <summary>Sonst zeigt das Formular nur an. Ein neues Turnier gehört noch niemandem, es legt nur an, wer verwaltet.</summary>
    public bool DarfBearbeiten => IstNeuModus
        ? DarfVerwalten
        : _benutzer.Darf(Berechtigung.TurniereBearbeiten, AktuelleInstanz);

    private void RechteMelden()
    {
        OnPropertyChanged(nameof(DarfBearbeiten));
        OnPropertyChanged(nameof(NeuBefehl));
        OnPropertyChanged(nameof(SpeichernBefehl));
        OnPropertyChanged(nameof(AbbrechenBefehl));
        OnPropertyChanged(nameof(LoeschenBefehl));
    }

    /// <summary>Issue #297-Nachzug: <see cref="TurnierKlonService"/> existiert seit #294, war aber in
    /// keiner UI verdrahtet (dokumentierte Scope-Lücke). "Aus Vorlage erstellen" legt eine neue Instanz an
    /// (echtes Turnier oder weitere Vorlage), löst nebenbei #46. Als Unterpunkt im "Neu"-Flyout statt
    /// eigener Ribbon-Gruppe (Nutzerwunsch aus #297-Test).</summary>
    public IReadOnlyList<RibbonAktion> NeuUnterpunkte => DarfVerwalten
        ? [new RibbonAktion { Header = "Aus Vorlage erstellen", AutomationId = "Befehlsleiste.AusVorlageErstellen", Befehl = AusVorlageErstellenCommand, Symbol = Symbol.Kopieren }]
        : [];

    /// <summary>Wer die Turnierdefinition wann angelegt und geändert hat (#660).</summary>
    public ProtokollViewModel Protokoll { get; }

    /// <summary>Jemand anderes hat das Turnier inzwischen geändert (#656). „Neu laden“ richtet der Composite ein, denn es
    /// betrifft alle Reiter.</summary>
    public KonfliktViewModel Konflikt { get; }

#pragma warning disable S107 // ein Formular: Laden, Prüfen, Speichern, Klonen und Löschen eines Turniers; drei Parameter sind schon eigene Kind-ViewModels (#513)
    public TurnierkopfViewModel(
        TurnierInstanzService service, TurnierkopfSpeicherung speicherung, TurnierValidator validator, IDialogService dialogService,
        RegelwerkService regelwerkService, TurnierKlonService klonService,
        AuslosungsfilterViewModel filter, TitelGastgeberViewModel titelGastgeber, TurnierQuotenViewModel quoten,
        IAktuellerBenutzer benutzer, ProtokollViewModel protokoll, KonfliktViewModel konflikt, ILogger<TurnierkopfViewModel> logger)
#pragma warning restore S107
    {
        Protokoll = protokoll;
        Konflikt = konflikt;
        _speicherung = speicherung;
        _logger = logger;
        _service = service;
        _validator = validator;
        _dialogService = dialogService;
        _regelwerkService = regelwerkService;
        _klonService = klonService;
        _benutzer = benutzer;
        Filter = filter;
        Filter.Geaendert += OnFilterGeaendert;
        Quoten = quoten;
        Quoten.GastregelSetzen(id => Gastregel.IstGast(Filter.VerbandFilter?.Wert, Filter.LandId, id));
        Quoten.Geaendert += OnQuotenGeaendert;
        TitelGastgeber = titelGastgeber;
        TitelGastgeber.Geaendert += AenderungMerken;
        _sperre = new(SperreMelden);
        Status = new TurnierStatusViewModel(vorlageAnbieten: DarfVerwalten);
        Status.EingabeGeaendert += AenderungMerken;
    }

    /// <summary>Lädt Verbände/Länder/Regelwerke einmalig — vom Composite (<see cref="TurnierlisteViewModel"/>)
    /// beim Navigieren aufgerufen, bevor die Instanzauswahl das Formular erstmals befüllt.</summary>
    public async Task StammdatenLadenAsync()
    {
        using var vorgang = _logger.Vorgang("Turnierkopf: Stammdaten laden", "Stammdaten werden geladen …");
        await Filter.StammdatenLadenAsync();
        Quoten.StammdatenSetzen(Filter.Verbaende, Filter.Laender);
        using (_logger.Vorgang("Turnierkopf: Regelwerke abfragen"))
            Regelwerke = new ObservableCollection<Regelwerk>(await _regelwerkService.AlleAbrufenAsync());
        await TitelGastgeber.LadenAsync();
    }

    /// <summary>Vom Composite gesetzt, wenn sich die geteilte Instanzauswahl ändert. Der Lade-Schutz
    /// (<see cref="BefuellenBeginnen"/>) umspannt die gesamte Methode inkl. der nachfolgenden
    /// async-Ladeschritte, damit während des Ladens ausgelöste Zwischen-Änderungen nicht fälschlich
    /// IsDirty setzen.</summary>
    public async Task InstanzSetzenAsync(TurnierInstanz? instanz)
    {
        using var sperre = EingabeSperren();
        using var vorgang = _logger.Vorgang($"Turnierkopf: Turnier setzen (Instanz {instanz?.Id})");
        var instanzGewechselt = AktuelleInstanz?.Id != instanz?.Id || IstNeuModus || IstLadenGescheitert;
        AktuelleInstanz = instanz;
        BefuellenBeginnen();
        try
        {
            FormularZeigen(instanz);
            if (instanz is null) AufklappzustandSetzen();
            else await DetailLadenAsync(instanz, instanzGewechselt);
        }
        finally
        {
            BefuellenBeenden();
        }
    }

    /// <summary>Während das Formular befüllt wird, gilt nichts als Nutzeränderung — auch der Auslosungsfilter
    /// und die Statusauswahl reagieren so lange nicht auf Rückschreibungen ihrer ComboBoxen.</summary>
    private void BefuellenBeginnen()
    {
        _populiertGerade++;
        Filter.ReaktionenAussetzen();
        Status.ReaktionenAussetzen();
    }

    private void BefuellenBeenden()
    {
        Status.ReaktionenFortsetzen();
        Filter.ReaktionenFortsetzen();
        _populiertGerade--;
    }

    // Alles, was ohne Datenbankzugriff feststeht.
    private void FormularZeigen(TurnierInstanz? instanz)
    {
        FormularAktiv = instanz is not null;
        IstLadenGescheitert = false;
        IstNeuModus = false;
        if (instanz is null)
        {
            FormularLeeren();
            Status.Leeren();
        }
        else FormularBefuellen(instanz);
        IsDirty = false;
        Fehlermeldung = null;
        Konflikt.Schliessen();
        AktualisiereFormularFehler();
    }

    private void FormularLeeren()
    {
        Protokoll.Zeigen(null);
        Name = Beschreibung = Variante = SaisonOderJahr = ZielMannschaftsanzahl = Startdatum = Enddatum = "";
        Kategorie = TurnierKategorie.Benutzerdefiniert;
        Filter.Setzen(null, null, MannschaftsartFilter.Alle);
        StandardRegelwerk = _keinStandardRegelwerk;
        DynamischeTeamstaerke = false;
        FuerAlleSichtbar = false;
        TitelGastgeber.TitelverteidigerSetzen(Filter.Wert, []);
        LogoDaten = null;
        Quoten.Leeren();
        TitelGastgeber.GastgeberSetzen(Filter.Wert, []);
        TitelGastgeber.NeuesTurnier();
    }

    // Verband und Land setzt der Filter atomar (siehe AuslosungsfilterViewModel.AuslosungsfilterSetzen) —
    // sequenzielle Zuweisung führte zu sporadisch leeren Feldern beim Wechsel zwischen Turniervorlagen.
    private void FormularBefuellen(TurnierInstanz instanz)
    {
        Name = instanz.Name;
        Beschreibung = instanz.Beschreibung;
        Variante = instanz.Variante;
        SaisonOderJahr = instanz.SaisonOderJahr;
        ZielMannschaftsanzahl = instanz.ZielMannschaftsanzahl?.ToString() ?? "";
        Kategorie = instanz.Kategorie;
        Startdatum = instanz.Startdatum?.Year.ToString() ?? "";
        Enddatum = instanz.Enddatum?.Year.ToString() ?? "";
        Filter.Setzen(instanz.VerbandId, instanz.LandId, instanz.MannschaftsartFilter);
        StandardRegelwerk = StandardRegelwerkOptionen.FirstOrDefault(o => o.Wert?.Id == instanz.StandardRegelwerkId) ?? _keinStandardRegelwerk;
        DynamischeTeamstaerke = instanz.DynamischeTeamstaerkeAktiv;
        FuerAlleSichtbar = instanz.FuerAlleSichtbar;
        // Die Titelverteidiger kommen mit dem Detail (DetailLadenAsync); bis dahin keine des vorigen Turniers zeigen.
        TitelGastgeber.TitelverteidigerSetzen(Filter.Wert, []);
        Status.Zeigen(instanz.Status);
        LogoDaten = instanz.Logo;
        // Die Quoten lädt erst DetailLadenAsync; bis dahin keine Zeilen des vorigen Turniers prüfen (#595).
        Quoten.Leeren();
        Protokoll.Zeigen(null);
    }

    // Gastgeber, Quoten und die Eingangskapazität der ersten Runde stehen nicht in der Turnierliste.
    /// <summary>#624: Die Runden stehen erst im Detail – danach richtet sich, ob „Kein Standard“ und Regelwerke ohne
    /// Verfahren noch wählbar sind. Die Auswahl bleibt dabei dieselbe, die Änderung gilt nicht als Nutzeränderung.</summary>
    private void StandardOptionenAnRundenPassen(TurnierInstanz? detail)
    {
        bool braucht = detail?.Runden.Any(r => r.Rundenart.IstKoRunde() && r.RegelwerkId is null) ?? false;
        if (braucht == StandardBrauchtVerfahren) return;

        int? gewaehlt = StandardRegelwerk?.Wert?.Id;
        _populiertGerade++;
        try
        {
            StandardBrauchtVerfahren = braucht;
            // Gespeicherten Wert nie still gegen einen anderen tauschen (Bestand mit ungeeignetem Standard): fehlt er
            // in der engeren Liste, bleibt die Auswahl unverändert – der Service lehnt das Speichern dann ab.
            if (StandardRegelwerkOptionen.FirstOrDefault(o => o.Wert?.Id == gewaehlt) is { } passend)
                StandardRegelwerk = passend;
        }
        finally { _populiertGerade--; }
    }

    /// <summary>#709: Nach dem Speichern der Runden neu bewerten, ob eine K.-o.-Runde ohne eigenes Regelwerk den Standard
    /// braucht – sonst blieben die Optionen bis zum Neuladen veraltet. Läuft unter dem DbContext-Schutz des Aufrufers.</summary>
    public async Task StandardOptionenNachRundenAktualisierenAsync(int instanzId)
    {
        // Hat ein Turnierwechsel den Kopf inzwischen auf ein anderes Turnier gesetzt, gehören die Runden nicht zu ihm.
        if (AktuelleInstanz?.Id != instanzId) return;
        var detail = await _service.FindenNachIdMitRundenAsync(instanzId);
        StandardOptionenAnRundenPassen(detail);
        Protokoll.Zeigen(detail);
    }

    /// <summary>Speichern in den Reitern Vorbelegungen und Turnierteam ändert das Turnier mit (#660): beim Zurückwechseln
    /// neu gezeigt, ohne das Formular anzufassen.</summary>
    public async Task ProtokollAktualisierenAsync()
    {
        if (AktuelleInstanz is not { } instanz || IstNeuModus) return;
        await Protokoll.NamenLadenAsync();
        Protokoll.Zeigen(await _service.FindenNachIdMitRundenAsync(instanz.Id));
    }

    private async Task DetailLadenAsync(TurnierInstanz instanz, bool aufklappzustandSetzen)
    {
        try
        {
            var detail = await _service.FindenNachIdMitRundenAsync(instanz.Id);
            StandardOptionenAnRundenPassen(detail);
            await Protokoll.NamenLadenAsync();
            Protokoll.Zeigen(detail);
            var ersteRundeEingang = detail?.Runden.OrderBy(r => r.Reihenfolge).FirstOrDefault()?.EingangsMannschaftsanzahl;
            // Erst die Quoten: Gastquoten entscheiden, wen die Auswahllisten zeigen (#373).
            await Quoten.LadenAsync(instanz.Id, ersteRundeEingang);
            TitelGastgeber.TitelverteidigerSetzen(TitelGastgeberFilter, detail?.Titelverteidiger.OrderBy(t => t.Id).Select(t => t.MannschaftId).ToList() ?? [], vollstaendig: detail is not null);
            TitelGastgeber.GastgeberSetzen(TitelGastgeberFilter, detail?.Gastgeber.Select(g => g.MannschaftId).ToList() ?? []);
        }
        catch (Exception ex)
        {
            IstLadenGescheitert = true;
            FormularAktiv = false;
            Fehlermeldung = Fehlertext.Fuer(ex);
        }
        finally
        {
            if (aufklappzustandSetzen) AufklappzustandSetzen();
            // Die Quoten kommen erst jetzt dazu – ihre Prüfung gehört zum geladenen Stand (#595).
            AktualisiereFormularFehler();
        }
    }

    // ── Ribbon-Befehle ────────────────────────────────────────────────────────

    [RelayCommand]
    private async Task Neu()
    {
        // Das laufende Neuladen überschriebe das leere Formular (#856). Kein CanExecute: Der Knopf flackerte sonst bei
        // jedem Turnierwechsel. Gewartet wird auf alle Reiter, solange bleibt das Formular gesperrt.
        using var sperre = EingabeGesperrt ? EingabeSperren() : null;
        if (sperre is not null) await DbContextSchutz.LeerlaufAbwartenAsync();

        // Nur bei offenem Kopf: Offene Runden bleiben stehen und kommen erst beim Speichern des neuen Turniers zur
        // Sprache (#820)
        if (HatUngespeicherteAenderungen && !await AenderungBestaetigtAsync()) return;

        BefuellenBeginnen();
        try
        {
            AktuelleInstanz = null;
            FormularAktiv = true;
            IstNeuModus = true;
            FormularLeeren();
            Status.Zeigen(StatusFuerNeueInstanz);
            Fehlermeldung = null;
            AufklappzustandSetzen();
        }
        finally
        {
            BefuellenBeenden();
        }
        IsDirty = true;
        AktualisiereFormularFehler();
    }

    [RelayCommand]
    private async Task AusVorlageErstellenAsync()
    {
        // Vor dem Öffnen fragen — der Erstellen-Dialog ist selbst ein ContentDialog, nur einer kann offen sein.
        if (!await AenderungBestaetigtAsync()) return;

        var viewModel = new AusVorlageErstellenViewModel(_service, _klonService);
        await _dialogService.AusVorlageErstellenAnzeigenAsync(viewModel);
        if (viewModel.ErstellteInstanz is { } neu)
            InstanzGeaendert?.Invoke(neu);
    }

    [RelayCommand]
    private async Task LogoWaehlenAsync()
    {
        var daten = await _dialogService.BilddateiWaehlenAsync();
        if (daten is not null) LogoDaten = daten;
    }

    [RelayCommand]
    private void LogoEntfernen() => LogoDaten = null;

    [RelayCommand(CanExecute = nameof(KannSpeichern))]
    private async Task Speichern()
    {
        if (VorSpeichernBestaetigen is { } bestaetigen && !await bestaetigen()) return;

        await SchreibenAsync();
    }

    /// <summary>Speichert den Kopf mit dem bisherigen Status, die neue Wahl bleibt ungespeichert stehen (#859): Eine neue
    /// K.-o.-Runde braucht das neue Standard-Regelwerk, der neue Status sperrte sie. <c>false</c> = gescheitert.</summary>
    public async Task<bool> OhneStatusSpeichernAsync()
    {
        if (!StatusGeaendert) return true;
        var gewaehlt = Status.Wert;
        Status.Zeigen(AktuelleInstanz!.Status);
        bool gespeichert = await SchreibenAsync();
        Status.Zeigen(gewaehlt);
        IsDirty = true;
        return gespeichert;
    }

    private async Task<bool> SchreibenAsync()
    {
        using var sperre = EingabeSperren();
        using var schutz = await DbContextSchutz.BetretenAsync();
        // Hat ein Turnierwechsel das Formular während des Wartens neu befüllt, gibt es nichts mehr zu speichern.
        if (!KannSpeichern()) return false;

        Fehlermeldung = null;
        Konflikt.Schliessen();
        try
        {
            using var vorgang = _logger.Vorgang($"Turnierkopf: speichern (Instanz {AktuelleInstanz?.Id})", "Turnier wird gespeichert …");
            var gespeichert = IstNeuModus ? await ErstellenAsync() : await AktualisierenAsync();
            if (gespeichert is null) return false;

            if (IstNeuModus) AlsGespeichertUebernehmen(gespeichert);
            IsDirty = false;
            InstanzGeaendert?.Invoke(gespeichert);
            return true;
        }
        catch (KonfliktException ex)
        {
            await Konflikt.TurnierZeigenAsync(ex.Konflikt);
            return false;
        }
        catch (Exception ex)
        {
            Fehlermeldung = Fehlertext.Fuer(ex);
            return false;
        }
    }

    // Sofort, nicht erst mit dem Neuladen: Scheitert das, legte das nächste Speichern sonst ein zweites Turnier an (#856).
    private void AlsGespeichertUebernehmen(TurnierInstanz neu)
    {
        AktuelleInstanz = neu;
        IstNeuModus = false;
        Status.Zeigen(neu.Status);
    }

    // Quoten kommen erst nach dem ersten Speichern dazu — sie brauchen die Id des Turniers.
    private Task<TurnierInstanz> ErstellenAsync() => _service.ErstellenAsync(new TurnierInstanzErstellenEingabe(
        Name: Name, Beschreibung: Beschreibung, SaisonOderJahr: SaisonOderJahr, Kategorie: Kategorie,
        ZielMannschaftsanzahl: ParseZielAnzahl(ZielMannschaftsanzahl), Startdatum: ParseJahr(Startdatum),
        Enddatum: ParseJahr(Enddatum), Status: Status.Wert,
        VerbandId: Filter.VerbandId, LandId: Filter.LandId, MannschaftsartFilter: Filter.Mannschaftsart,
        StandardRegelwerkId: StandardRegelwerk.Wert?.Id, Logo: LogoDaten,
        TitelverteidigerIds: TitelGastgeber.TitelverteidigerIds(), Variante: Variante,
        GastgeberIds: TitelGastgeber.GastgeberIds(), DynamischeTeamstaerkeAktiv: DynamischeTeamstaerke,
            FuerAlleSichtbar: FuerAlleSichtbar));

    private async Task<TurnierInstanz?> AktualisierenAsync()
    {
        if (AktuelleInstanz is not { } instanz) return null;

        // Erst alles prüfen, dann speichern: ungültige Quoten lassen auch die Basisdaten ungespeichert.
        var quoten = Quoten.GepruefteEingaben();
        var eingabe = new TurnierInstanzVollAktualisierenEingabe(
            Name: Name, Beschreibung: Beschreibung, SaisonOderJahr: SaisonOderJahr, Kategorie: Kategorie,
            ZielMannschaftsanzahl: ParseZielAnzahl(ZielMannschaftsanzahl), Startdatum: ParseJahr(Startdatum),
            Enddatum: ParseJahr(Enddatum), Status: Status.Wert,
            VerbandId: Filter.VerbandId, LandId: Filter.LandId, MannschaftsartFilter: Filter.Mannschaftsart,
            StandardRegelwerkId: StandardRegelwerk.Wert?.Id, Logo: LogoDaten,
            TitelverteidigerIds: TitelGastgeber.TitelverteidigerIds(), Variante: Variante,
            GastgeberIds: TitelGastgeber.GastgeberIds(), DynamischeTeamstaerkeAktiv: DynamischeTeamstaerke,
            FuerAlleSichtbar: FuerAlleSichtbar);
        await _speicherung.SpeichernAsync(instanz.Id, eingabe, quoten);
        return instanz;
    }

    [RelayCommand(CanExecute = nameof(KannAbbrechen))]
    private async Task Abbrechen()
    {
        using var schutz = await DbContextSchutz.BetretenAsync();
        if (!KannAbbrechen()) return;
        using var vorgang = _logger.Vorgang($"Turnierkopf: abbrechen (Instanz {AktuelleInstanz?.Id})", "Änderungen werden verworfen …");
        await InstanzSetzenAsync(IstNeuModus ? null : AktuelleInstanz);
    }

    [RelayCommand(CanExecute = nameof(KannLoeschen))]
    private async Task Loeschen()
    {
        // Gelöscht wird die Instanz, die die Rückfrage genannt hat — auch wenn ein Turnierwechsel
        // AktuelleInstanz umsetzt, bis der Schutz frei ist.
        if (AktuelleInstanz is not { } instanz) return;
        var bestaetigt = await _dialogService.BestaetigenAsync(
            "Turnier löschen",
            $"Soll '{instanz.Name}' wirklich gelöscht werden?\n\nDabei werden alle Spiele, Auslosungen und Simulationsläufe mitgelöscht.");
        if (!bestaetigt) return;

        using var sperre = EingabeSperren();
        using var schutz = await DbContextSchutz.BetretenAsync();
        Fehlermeldung = null;
        try
        {
            using var vorgang = _logger.Vorgang($"Turnierkopf: Turnier löschen (Instanz {instanz.Id})", "Turnier wird gelöscht …");
            await _service.LoeschenAsync(instanz.Id);
            InstanzGeaendert?.Invoke(null);
        }
        catch (Exception ex)
        {
            Fehlermeldung = Fehlertext.Fuer(ex);
        }
    }

    // ── Validierung ───────────────────────────────────────────────────────────

    private void AktualisiereFormularFehler()
    {
        if (!FormularAktiv) { FormularFehler = []; return; }

        FormularFehler =
        [
            .. EingabeFehler(),
            .. _validator.BasisdatenValidieren(
                Name, SaisonOderJahr, ParseZielAnzahl(ZielMannschaftsanzahl), ParseJahr(Startdatum), ParseJahr(Enddatum), LogoDaten).Meldungen,
            .. Quoten.MeldungenAktualisieren(),
        ];
    }

    /// <summary>Texte, die sich nicht in Zahlen wandeln lassen; Feldschlüssel wie im <see cref="TurnierValidator"/>.</summary>
    private IEnumerable<Feldfehler> EingabeFehler()
    {
        if (!string.IsNullOrWhiteSpace(ZielMannschaftsanzahl) && ParseZielAnzahl(ZielMannschaftsanzahl) is null)
            yield return new("Mannschaftsanzahl muss eine Zahl ≥ 2 sein.", nameof(TurnierInstanz.ZielMannschaftsanzahl));
        if (!string.IsNullOrWhiteSpace(Startdatum) && ParseJahr(Startdatum) is null)
            yield return new("Startjahr muss eine Jahreszahl zwischen 1800 und 2100 sein.", nameof(TurnierInstanz.Startdatum));
        if (!string.IsNullOrWhiteSpace(Enddatum) && ParseJahr(Enddatum) is null)
            yield return new("Endjahr muss eine Jahreszahl zwischen 1800 und 2100 sein.", nameof(TurnierInstanz.Enddatum));
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(FormularAktiv) or nameof(IstNeuModus)) QuotenSichtbarkeitMelden();
        if (e.PropertyName is nameof(AktuelleInstanz) or nameof(IstNeuModus)) RechteMelden();
        if (_formFelder.Contains(e.PropertyName!)) AenderungMerken();
    }

    /// <summary>Der Nutzer hat im Formular etwas geändert — in einem eigenen Feld oder in einem der Bereiche.
    /// Während das Formular befüllt wird, zählt nichts als Änderung.</summary>
    private void AenderungMerken()
    {
        if (_populiertGerade > 0) return;
        IsDirty = true;
        AktualisiereFormularFehler();
    }

    private bool KannSpeichern() => FormularAktiv && IsDirty && !HatFormularFehler;
    private bool KannAbbrechen() => FormularAktiv && IsDirty;

    public bool HatUngespeicherteAenderungen => FormularAktiv && IsDirty;
    private bool KannLoeschen() => AktuelleInstanz is not null && !IstNeuModus;

    private static int? ParseZielAnzahl(string text)
    {
        var t = text.Trim();
        if (string.IsNullOrEmpty(t)) return null;
        return int.TryParse(t, out var n) && n >= 2 ? n : null;
    }

    private static DateOnly? ParseJahr(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        return int.TryParse(text.Trim(), out var jahr) && jahr >= 1800 && jahr <= 2100
            ? new DateOnly(jahr, 1, 1)
            : null;
    }
}
