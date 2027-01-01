using Fussballturnierverwaltung.Application.Auslosungen;
using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Turniere.Eingaben;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>ViewModel-Zeile für die Rundenliste — Spiegel einer <see cref="TurnierRunde"/>, reiner UI-Zustand
/// bis zum nächsten Speichern. Bewusst ein reiner Datenträger ohne eigene Änderungs-/Berechnungslogik — die
/// Formulare binden NICHT direkt auf diese Instanz, sondern nur die Rundenliste und die (nur lesenden)
/// Übergangsregel-Zeilen referenzieren sie per Objektidentität.</summary>
public partial class RundeZeile : ObservableObject
{
    /// <summary>Wie die Gruppen dieser Runde heißen (#710) – abgeleitet aus der Listenposition, nicht gespeichert und
    /// keine Nutzereingabe; setzt <see cref="RundenViewModel"/>.</summary>
    public Gruppenbezeichnung Bezeichnung { get; set; } = Gruppenbezeichnung.Buchstaben;

    public static readonly RegelwerkOption KeinRegelwerk = new("— Turnierstandard —", null);
    public static readonly VorgegebeneAuslosungsartOption KeineAuslosungsartVorgabe = new("— frei wählbar —", null);
    public static readonly StandardRanglisteOption KeineStandardRangliste = new("— keine —", null);
    public static readonly LaenderRanglisteOption KeineLaenderRangliste = new("— keine —", null);

    public int? Id { get; set; }

    [ObservableProperty] private string _name = "";
    [ObservableProperty] private Rundenart _rundenart = Rundenart.Liga;
    [ObservableProperty] private int _eingangsMannschaftsanzahl = 8;
    [ObservableProperty] private int _ausgangsMannschaftsanzahl = 4;
    [ObservableProperty] private int? _gruppenAnzahl;
    [ObservableProperty] private int? _anzahlSpieltage;
    [ObservableProperty] private bool _mitRueckspiel;
    [ObservableProperty] private bool _auswaertstorRegelAktiv;
    [ObservableProperty] private bool _neutralerSpielort;
    [ObservableProperty] private int _ueberraschungsfaktor;
    [ObservableProperty] private Spielbedeutung _spielbedeutung;
    [ObservableProperty] private Punktevortrag _punktevortrag;
    [ObservableProperty] private RegelwerkOption _regelwerk = KeinRegelwerk;
    [ObservableProperty] private bool _paarungFestVorgegeben;
    [ObservableProperty] private VorgegebeneAuslosungsartOption _vorgegebeneAuslosungsart = KeineAuslosungsartVorgabe;
    [ObservableProperty] private StandardRanglisteOption _standardRangliste = KeineStandardRangliste;
    [ObservableProperty] private Topfregel _topfregel = Topfregel.NachRangliste;
    [ObservableProperty] private LaenderRanglisteOption _laenderRangliste = KeineLaenderRangliste;
    [ObservableProperty] private int? _meisterTopLaenderAnzahl;
    [ObservableProperty] private int _gegnerJeTopf = 2;

    // Issue #372: im Editor nicht bearbeitbar (stammt aus dem Seed), wird beim Speichern unverändert durchgereicht.
    public string? KombinationstabelleJson { get; set; }
    public string? TopfrasterJson { get; set; }

    // Issue #356: reiner Datenträger — angezeigt und geändert wird über RundenFormularViewModel.RegelVorgabeOptionen.
    public IReadOnlyList<AuslosungsRegelArt> VorgegebeneAuslosungsregeln { get; set; } = [];

    // Issue #475: reiner Datenträger — angezeigt und geändert über RundenFormularViewModel.VorgegebeneGruppenposition.
    public Gruppenposition VorgegebeneGruppenposition { get; set; }

    // Issue #487: reine Datenträger — angezeigt und geändert über RundenFormularViewModel.Gruppenkoepfe.
    public IReadOnlyList<int> GastgeberGruppen { get; set; } = [];
    public int? TitelverteidigerGruppe { get; set; }

    // Issue #420: reiner Datenträger — angezeigt und geändert über RundenFormularViewModel.TabellenBereiche.
    public IReadOnlyList<TabellenBereichEingabe> TabellenBereiche { get; set; } = [];

    /// <summary>Reine Anzeige in der Rundenliste (#187, seit #348 im Runden-Reiter): gesetzt, wenn die ausgehenden
    /// Übergangsregeln nicht zur Ausgangsanzahl passen — berechnet von <c>RundenViewModel</c>, nie gespeichert.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatUnstimmigkeit))]
    private string? _unstimmigkeitText;
    public bool HatUnstimmigkeit => UnstimmigkeitText is not null;

    // ── Prüffehler (#601), gesetzt von RundenMeldungen, nie gespeichert ──────

    /// <summary>Fehler an den Feldern der Runde selbst (Feldmarkierung im Rundenformular).</summary>
    [ObservableProperty] private IReadOnlyList<Feldfehler> _meldungen = [];

    /// <summary>Fehler an den Tabellenbereichen, Unterzeile = Position in <see cref="TabellenBereiche"/>.</summary>
    [ObservableProperty] private IReadOnlyList<Feldfehler> _bereichsMeldungen = [];

    /// <summary>Alle Fehler dieser Runde, auch die ihrer ausgehenden Übergangsregeln – für das Symbol in der Rundenliste.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatFehler))]
    [NotifyPropertyChangedFor(nameof(Marke))]
    [NotifyPropertyChangedFor(nameof(HatMarke))]
    private int _fehlerAnzahl;
    public bool HatFehler => FehlerAnzahl > 0;

    // ── Übergangsvorschlag (#167), gesetzt vom UebergangsVorschlagViewModel, nie gespeichert ──

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Marke))]
    [NotifyPropertyChangedFor(nameof(HatMarke))]
    private bool _vorschlagVorhanden;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Marke))]
    [NotifyPropertyChangedFor(nameof(HatMarke))]
    private bool _hatEingehendeRegel;

    /// <summary>Marke in der Rundenliste: „Vorschlag“ (bei Fehler „Vorschlag · Fehler“), nach der Übernahme „Regel“;
    /// die erste Runde hat weder noch.</summary>
    public string? Marke => VorschlagVorhanden
        ? HatFehler ? "Vorschlag · Fehler" : "Vorschlag"
        : HatEingehendeRegel ? "Regel" : null;
    public bool HatMarke => Marke is not null;
}
