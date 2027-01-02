using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Spielplan;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Helpers;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

public class UebergreifendeRangfolgeAnzeige
{
    public int Platzierung { get; init; }
    public int AnzahlBeste { get; init; }
    public string ZielRundeName { get; init; } = "";
    public IReadOnlyList<TabellenEintrag> Rangfolge { get; init; } = [];
}

/// <summary>Tabellen der fokussierten Runde (#438): Gruppen- und Ligatabellen, Tabellenzonen,
/// Heim-/Auswärts-/Halbserienansicht und die gruppenübergreifende Rangfolge der Besten. Kind-ViewModel von
/// <see cref="TurnierBaumViewModel"/> (immer aktueller Stand) und von <see cref="TabellenVerlaufViewModel"/> (auch der
/// Stand nach einem Spieltag, <see cref="SpieltagZeigen"/>, #480) — Einstieg ist
/// <see cref="FokusRundeSetzenAsync"/>; Fehler meldet es über <see cref="FehlerGemeldet"/>, die Anzeige liegt
/// beim Eltern-ViewModel.</summary>
public partial class RundenTabellenViewModel : ObservableObject
{
    private readonly TabellenService _tabellenService;
    private readonly UebergangsregelService _uebergangsregelService;
    private readonly RelayCommand<TabellenAnsicht?> _ligaAnsichtWaehlenBefehl;
    private TurnierRunde? _fokusRunde;
    // Alle Runden des Turniers: Die Gruppenbezeichnung einer Runde hängt von den übrigen Gruppenphasen ab (#710).
    private IReadOnlyList<TurnierRunde> _alleRunden = [];

    /// <summary>Neue Fehlermeldung des Tabellenladens; <c>null</c> räumt die bisherige ab.</summary>
    public event Action<string?>? FehlerGemeldet;

    /// <summary>Gemeinsamer Schutz der Turnierdurchführung (#415): Das Umschalten von Spieltag und
    /// Liga-Ansicht lädt die Tabelle neu und darf dabei weder eine laufende Spielplan-Aktion noch einen
    /// Turnier-/Reiterwechsel treffen.</summary>
    public DbContextReentrancySchutz DbContextSchutz { get; set; } = new();

    public RundenTabellenViewModel(TabellenService tabellenService, UebergangsregelService uebergangsregelService)
    {
        _tabellenService = tabellenService;
        _uebergangsregelService = uebergangsregelService;

        _ligaAnsichtWaehlenBefehl = new RelayCommand<TabellenAnsicht?>(a => AusgewaehlteLigaAnsicht = a ?? TabellenAnsicht.Gesamt);
    }

    // ── Fokussierte Runde ─────────────────────────────────────────────────────

    /// <summary>Stellt die Anzeige auf die Runde um und lädt ihre Tabellen; bei einer K.-o.-Runde (oder
    /// <c>null</c>) zeigt dieses ViewModel nichts. <paramref name="alleRunden"/> bestimmen die Gruppenbezeichnung (#710).</summary>
    public async Task FokusRundeSetzenAsync(TurnierRunde? runde, IReadOnlyList<TurnierRunde> alleRunden)
    {
        _alleRunden = alleRunden;
        FokusWechseln(runde);
        AnzeigeartSetzen(runde?.Rundenart);
        ZeigtVortragSpalte = runde is { Punktevortrag: not Punktevortrag.Keine };
        if (ZeigtTabelle) await TabelleLadenAsync();
    }

    // Spieltag und Ansicht gehören zur bisherigen Runde und fallen auf den Standard zurück. Solange das läuft,
    // ist keine Runde fokussiert — sonst lüde jeder der beiden Änderungs-Haken die Tabelle der alten Runde neu.
    private void FokusWechseln(TurnierRunde? runde)
    {
        if (runde?.Id != _fokusRunde?.Id) FokussierteGruppenNummer = null;

        _fokusRunde = null;
        SpieltagZeigen(null);
        AusgewaehlteLigaAnsicht = TabellenAnsicht.Gesamt;
        Zonen = [];
        _fokusRunde = runde;
        OnPropertyChanged(nameof(ZeigtHinRueckrundenTabs));
    }

    private void AnzeigeartSetzen(Rundenart? rundenart)
    {
        ZeigtGruppenphase = rundenart == Rundenart.Gruppenphase;
        ZeigtLigaTabelle = rundenart is Rundenart.Liga or Rundenart.TopfLiga or Rundenart.SchweizerSystem;
        ZeigtBuchholzSpalte = rundenart == Rundenart.SchweizerSystem;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZeigtTabelle))]
    private bool _zeigtGruppenphase;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZeigtTabelle))]
    private bool _zeigtLigaTabelle;

    /// <summary>Die fokussierte Runde hat Tabellen — der Turnierbaum tritt dafür zurück.</summary>
    public bool ZeigtTabelle => ZeigtGruppenphase || ZeigtLigaTabelle;

    [ObservableProperty]
    private bool _zeigtBuchholzSpalte;

    /// <summary>Spalte „Vortrag“ bei einer Runde mit Punkteübernahme (#355).</summary>
    [ObservableProperty]
    private bool _zeigtVortragSpalte;

    // ── Tabellen ──────────────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatGruppenTabellenAnzeige))]
    [NotifyPropertyChangedFor(nameof(AnzeigeGruppenTabellen))]
    [NotifyPropertyChangedFor(nameof(ZeigtGruppenKarten))]
    [NotifyPropertyChangedFor(nameof(ZeigtEinzelneGruppe))]
    private ObservableCollection<GruppenTabelle> _gruppenTabellenAnzeige = [];
    public bool HatGruppenTabellenAnzeige => GruppenTabellenAnzeige.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AnzeigeGruppenTabellen))]
    [NotifyPropertyChangedFor(nameof(ZeigtGruppenKarten))]
    [NotifyPropertyChangedFor(nameof(ZeigtEinzelneGruppe))]
    private int? _fokussierteGruppenNummer;

    /// <summary>Alle Gruppen als Karten nebeneinander.</summary>
    public bool ZeigtGruppenKarten => HatGruppenTabellenAnzeige && FokussierteGruppenNummer is null;

    /// <summary>Nur eine Gruppe ist zu sehen — sie bekommt die volle Breite wie die Ligatabelle (#480).</summary>
    public bool ZeigtEinzelneGruppe => HatGruppenTabellenAnzeige && FokussierteGruppenNummer is not null;

    public IReadOnlyList<GruppenTabelle> AnzeigeGruppenTabellen =>
        FokussierteGruppenNummer is { } nr
            ? GruppenTabellenAnzeige.Where(g => g.GruppenNummer == nr).ToList()
            : GruppenTabellenAnzeige;

    public void FokussiereGruppe(int? gruppenNummer) => FokussierteGruppenNummer = gruppenNummer;

    /// <summary>Klick auf eine Gruppenkarte (Gruppennummer) — was daraus folgt, entscheidet der Besitzer.</summary>
    public event Action<int>? GruppeAngeklickt;

    [RelayCommand]
    private void GruppeAnklicken(GruppenTabelle? gruppe)
    {
        if (gruppe is not null) GruppeAngeklickt?.Invoke(gruppe.GruppenNummer);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatUebergreifendeRangfolgenAnzeige))]
    private ObservableCollection<UebergreifendeRangfolgeAnzeige> _uebergreifendeRangfolgenAnzeige = [];
    public bool HatUebergreifendeRangfolgenAnzeige => UebergreifendeRangfolgenAnzeige.Count > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatLigaTabelleAnzeige))]
    private ObservableCollection<TabellenEintrag> _ligaTabelleAnzeige = [];
    public bool HatLigaTabelleAnzeige => LigaTabelleAnzeige.Count > 0;

    /// <summary>Sätze unter der Ligatabelle zu ihren Entscheidungsspielen (#484); die der Gruppen stehen an der
    /// <see cref="GruppenTabelle"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatLigaEntscheidungshinweise))]
    private IReadOnlyList<string> _ligaEntscheidungshinweise = [];
    public bool HatLigaEntscheidungshinweise => LigaEntscheidungshinweise.Count > 0;

    /// <summary>Legende der Tabellenzonen der fokussierten Runde (Issue #358) — leer, wenn die Runde keine
    /// ausgehenden Übergangsregeln hat oder eine Teilansicht (Heim, Hinrunde …) gezeigt wird.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatZonenLegende))]
    private IReadOnlyList<ZonenLegendenEintrag> _zonenLegende = [];
    public bool HatZonenLegende => ZonenLegende.Count > 0;

    /// <summary>Alle Zonen der fokussierten Runde — auch dann, wenn eine Teilansicht sie in der Tabelle ausblendet
    /// (für die Bänder im Tabellenverlauf, #480).</summary>
    [ObservableProperty] private IReadOnlyList<TabellenZone> _zonen = [];

    // ── Stand nach Spieltag und Liga-Ansicht ──────────────────────────────────

    private int? _bisSpieltag;

    /// <summary>Gezeigter Stand: nach diesem Spieltag, <c>null</c> = aktueller Stand.</summary>
    public int? BisSpieltag => _bisSpieltag;

    /// <summary>Zeigt die Tabellen nach dem Spieltag bzw. mit <c>null</c> den aktuellen Stand (#480).</summary>
    public void SpieltagZeigen(int? spieltag)
    {
        if (_bisSpieltag == spieltag) return;
        _bisSpieltag = spieltag;
        OnPropertyChanged(nameof(BisSpieltag));
        TabelleNeuLadenMitSchutz();
    }

    [ObservableProperty] private TabellenAnsicht _ausgewaehlteLigaAnsicht = TabellenAnsicht.Gesamt;
    public bool ZeigtHinRueckrundenTabs => _fokusRunde?.MitRueckspiel == true;
    public ICommand LigaAnsichtWaehlenBefehl => _ligaAnsichtWaehlenBefehl;

    partial void OnAusgewaehlteLigaAnsichtChanged(TabellenAnsicht value) => TabelleNeuLadenMitSchutz();

    // ── Laden ─────────────────────────────────────────────────────────────────

    private void TabelleNeuLadenMitSchutz()
    {
        if (_fokusRunde is null) return;
        _ = DbContextSchutz.AusfuehrenAsync(TabelleLadenAsync, ex => FehlerGemeldet?.Invoke(Fehlertext.Fuer(ex)));
    }

    private async Task TabelleLadenAsync()
    {
        if (_fokusRunde is not { } runde) return;
        FehlerGemeldet?.Invoke(null);
        try
        {
            // Issue #358/#420: Zonen aus den ausgehenden Übergangsregeln und den Tabellenbereichen der Runde.
            var regeln = await _uebergangsregelService.AlleNachQuellRundeIdAsync(runde.Id);
            var zonen = await _tabellenService.ZonenErmittelnAsync(runde.Id, regeln);
            Zonen = zonen;

            if (ZeigtGruppenphase)
                await GruppenTabellenLadenAsync(runde.Id, regeln, zonen);
            else if (ZeigtLigaTabelle)
                await LigaTabelleLadenAsync(runde.Id, zonen);
        }
        catch (Exception ex)
        {
            TabellenLeeren();
            FehlerGemeldet?.Invoke(Fehlertext.Fuer(ex));
        }
    }

    // Nach einem Fehler gehören die Zeilen noch zur vorigen Runde, womöglich eines anderen Turniers (#836).
    private void TabellenLeeren()
    {
        GruppenTabellenAnzeige = [];
        UebergreifendeRangfolgenAnzeige = [];
        LigaTabelleAnzeige = [];
        LigaEntscheidungshinweise = [];
        ZonenLegende = [];
        Zonen = [];
    }

    // Issue #358: Der Sicher-Punkt gilt nur für den aktuellen Stand — bei einem historischen Spieltag passen die
    // möglichen Ränge nicht zur Tabelle.
    private bool MitSicherPunkt => _bisSpieltag is null;

    private async Task GruppenTabellenLadenAsync(
        int rundeId, IReadOnlyList<Uebergangsregel> regeln, IReadOnlyList<TabellenZone> zonen)
    {
        var tabellen = await _tabellenService.GruppenTabellenBerechnenAsync(rundeId, _bisSpieltag);
        if (_fokusRunde is { } runde)
            tabellen = [.. tabellen.Select(g => g.FuerAnzeige(runde, _alleRunden))];
        foreach (var gruppe in tabellen)
            TabellenZonen.Zuweisen(gruppe.Tabelle, zonen, gruppe.GruppenNummer, MitSicherPunkt);
        var hinweise = await EntscheidungshinweiseLadenAsync(rundeId);
        tabellen = [.. tabellen.Select(g => g with
        {
            Entscheidungshinweise = [.. hinweise.Where(h => h.GruppenNummer == g.GruppenNummer).Select(h => h.Text)]
        })];
        GruppenTabellenAnzeige = new ObservableCollection<GruppenTabelle>(tabellen);
        await UebergreifendeRangfolgenLadenAsync(regeln, zonen);
        ZonenLegende = TabellenZonen.Legende(zonen);
    }

    private async Task LigaTabelleLadenAsync(int rundeId, IReadOnlyList<TabellenZone> zonen)
    {
        // Heim-/Auswärts- und Halbserien-Tabellen sind keine Wertung für das Weiterkommen - ohne Zonen.
        if (AusgewaehlteLigaAnsicht != TabellenAnsicht.Gesamt) zonen = [];

        var tabelle = await _tabellenService.TabelleBerechnenAsync(rundeId, AusgewaehlteLigaAnsicht, _bisSpieltag);
        TabellenZonen.Zuweisen(tabelle, zonen, gruppenNummer: null, MitSicherPunkt);
        LigaTabelleAnzeige = new ObservableCollection<TabellenEintrag>(tabelle);
        LigaEntscheidungshinweise = AusgewaehlteLigaAnsicht == TabellenAnsicht.Gesamt
            ? [.. (await EntscheidungshinweiseLadenAsync(rundeId)).Select(h => h.Text)]
            : [];
        ZonenLegende = TabellenZonen.Legende(zonen);
    }

    // Wie die offenen Plätze gehören die Sätze nur zum aktuellen Stand.
    private async Task<IReadOnlyList<EntscheidungsspielHinweis>> EntscheidungshinweiseLadenAsync(int rundeId) =>
        _bisSpieltag is null ? await _tabellenService.EntscheidungsspielHinweiseAsync(rundeId) : [];

    private async Task UebergreifendeRangfolgenLadenAsync(
        IReadOnlyList<Uebergangsregel> ausgehendeRegeln, IReadOnlyList<TabellenZone> zonen)
    {
        var anzeigen = new List<UebergreifendeRangfolgeAnzeige>();
        foreach (var regel in ausgehendeRegeln)
        {
            if (regel.AnzahlBeste is { } anzahlBeste)
                anzeigen.Add(await RangfolgeDerBestenLadenAsync(regel, anzahlBeste, zonen));
        }

        UebergreifendeRangfolgenAnzeige = new ObservableCollection<UebergreifendeRangfolgeAnzeige>(anzeigen);
    }

    private async Task<UebergreifendeRangfolgeAnzeige> RangfolgeDerBestenLadenAsync(
        Uebergangsregel regel, int anzahlBeste, IReadOnlyList<TabellenZone> zonen)
    {
        var rangfolge = await _tabellenService.UebergreifendeRangfolgeBerechnenAsync(
            regel.QuellRundeId, regel.PlatzierungVon, _bisSpieltag);
        await BesteMarkierenAsync(rangfolge, regel, anzahlBeste, zonen);

        return new UebergreifendeRangfolgeAnzeige
        {
            Platzierung = regel.PlatzierungVon,
            AnzahlBeste = anzahlBeste,
            ZielRundeName = regel.ZielRunde.Name,
            Rangfolge = rangfolge
        };
    }

    // Beim Stand nach einem Spieltag ist noch niemand qualifiziert — dann nur die Farbe der Plätze der Besten (#480).
    private async Task BesteMarkierenAsync(
        IReadOnlyList<TabellenEintrag> rangfolge, Uebergangsregel regel, int anzahlBeste, IReadOnlyList<TabellenZone> zonen)
    {
        if (_bisSpieltag is not null)
        {
            TabellenZonen.BesteFaerben(rangfolge, zonen, regel.ZielRundeId, anzahlBeste);
            return;
        }
        var qualifikanten = await _uebergangsregelService.QualifikantenErmittelnAsync(regel.Id);
        TabellenZonen.BesteZuweisen(rangfolge, zonen, regel.ZielRundeId, anzahlBeste, qualifikanten.Values);
    }
}
