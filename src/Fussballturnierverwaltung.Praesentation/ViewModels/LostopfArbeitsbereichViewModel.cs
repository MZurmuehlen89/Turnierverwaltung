using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.Helpers;
using System.Collections.ObjectModel;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Was der Lostopf-Arbeitsbereich von seinem Eltern-ViewModel braucht: den geteilten Schutz des
/// DbContext, die gerade offene Auslosung und den Weg zurück (Detail neu laden, Fehler anzeigen).</summary>
public interface ILostopfArbeitsbereichKontext
{
    DbContextReentrancySchutz DbContextSchutz { get; }

    /// <summary>Die offene Auslosung — <c>null</c>, sobald Turnier oder Reiter gewechselt wurden (#413).</summary>
    Auslosung? AktuellesDetail { get; }

    Task DetailNeuLadenAsync(int auslosungId);

    void FehlerMelden(string? meldung);

    /// <summary>Eine fremde Änderung meldet der Reiter mit „Neu laden“ statt in der Fehlerzeile (#656).</summary>
    Task AusnahmeMeldenAsync(Exception fehler);

    /// <summary>Die Töpfe werden gerade nach Rangliste befüllt. Das Neuladen danach nimmt alle Teams aus den Töpfen
    /// wieder in den Teilnehmerpool — eine Pool-Änderung von zwischendurch ginge still verloren (#631).</summary>
    void BefuellungLaeuft(bool laeuft);
}

/// <summary>Arbeitsbereich einer offenen Auslosung: Liste der verfügbaren Teams mit ihren Filtern (#344, #421),
/// die Lostöpfe, Teams hinzufügen/entfernen/verschieben und die automatische Befüllung nach Rangliste (#119).
/// Kind-ViewModel von <see cref="AuslosungViewModel"/>. Den Schutz des geteilten DbContext betritt es nur an
/// seinen Einstiegspunkten (Befehle, Aufrufe aus dem Code-Behind) — er ist nicht wiedereintrittsfähig.</summary>
public partial class LostopfArbeitsbereichViewModel : ObservableObject
{
    private readonly ILostopfArbeitsbereichKontext _kontext;
    private readonly AuslosungService _auslosungService;
    private readonly RanglisteService _ranglisteService;
    private readonly LostopfBefuellung _befuellung;
    private readonly IDialogService _dialogService;
    private bool _befuellenGesperrt;

    public LostopfArbeitsbereichViewModel(
        ILostopfArbeitsbereichKontext kontext,
        AuslosungService auslosungService,
        RanglisteService ranglisteService,
        LostopfBefuellung befuellung,
        IDialogService dialogService)
    {
        _kontext = kontext;
        _auslosungService = auslosungService;
        _ranglisteService = ranglisteService;
        _befuellung = befuellung;
        _dialogService = dialogService;
        Filter = new TeilnehmerFilterViewModel(VerfuegbareTeilnehmer);
        Filter.Geaendert += GefilterteTeilnehmerAbgleichen;
    }

    // Beide Listen bleiben stabile Instanzen und werden nur abgeglichen (SammlungsAbgleich): eine neue
    // ItemsSource ließ die Verfügbar-Liste nach jeder Zuweisung nach oben springen (#388).
    public ObservableCollection<TeilnehmerAnzeige> VerfuegbareTeilnehmer { get; } = [];
    public ObservableCollection<TeilnehmerAnzeige> VerfuegbareTeilnehmerGefiltert { get; } = [];

    /// <summary>Text-, Verbands- und Länderfilter über der Verfügbar-Liste.</summary>
    public TeilnehmerFilterViewModel Filter { get; }

    private static (int?, string) TeilnehmerSchluessel(TeilnehmerAnzeige t) =>
        (t.MannschaftId, t.MannschaftId.HasValue ? "" : t.Name);

    // Ein Platzhalter behält seinen Schlüssel, wenn die Mannschaft dahinter feststeht oder wieder offen ist (#483) —
    // ohne diesen Vergleich bliebe der alte Eintrag stehen.
    private static bool GleicherQualifikant(TeilnehmerAnzeige ist, TeilnehmerAnzeige soll) =>
        ist.QualifikantId == soll.QualifikantId && ist.PlatzhalterText == soll.PlatzhalterText;

    /// <summary>Die Mannschaften hinter den Platzhaltern der gezeigten Auslosung.</summary>
    private Qualifikanten _qualifikanten = Qualifikanten.Keine;

    private void GefilterteTeilnehmerAbgleichen() =>
        SammlungsAbgleich.Abgleichen(
            VerfuegbareTeilnehmerGefiltert,
            VerfuegbareTeilnehmer.Where(Filter.Passt).ToList(),
            TeilnehmerSchluessel,
            GleicherQualifikant);

    // Stabile Instanz, abgeglichen statt neu angelegt (#388) — sonst verlieren die Topf-Listen ihre Scrollposition.
    public ObservableCollection<LostopfViewModel> Lostoepfe { get; } = [];

    // ── Automatische Lostopf-Zuordnung via Rangliste (Issue #119) ────────────────
    private static readonly RanglisteOption _keineRangliste = new("— Keine —", null);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RanglisteOptionen))]
    private ObservableCollection<Rangliste> _alleRanglisten = [];

    [ObservableProperty] private RanglisteOption _ausgewaehlteRanglisteOption = _keineRangliste;

    // Gecacht statt bei jedem Zugriff neu projiziert: die WinUI3-ComboBox gleicht SelectedItem per Referenz
    // ab, eine programmatische Vorauswahl (Standard-Rangliste der Runde, #349) braucht daher dieselben
    // Option-Instanzen, die auch als ItemsSource gebunden sind.
    private IReadOnlyList<RanglisteOption> _ranglisteOptionen = [_keineRangliste];
    // Auslosung, für die die Standard-Rangliste zuletzt vorausgewählt wurde — nur beim Wechsel der Auslosung
    // neu vorauswählen, sonst überschriebe jedes Detail-Neuladen (z.B. nach dem Befüllen) eine Handauswahl.
    private int? _ranglisteVorausgewaehltFuerAuslosungId;
    public IReadOnlyList<RanglisteOption> RanglisteOptionen => _ranglisteOptionen;

    partial void OnAlleRanglistenChanged(ObservableCollection<Rangliste> value) =>
        _ranglisteOptionen = [_keineRangliste, .. value.Select(r => new RanglisteOption(r.Name, r))];

    /// <summary>Eine andere Rangliste für die Automatik gewählt — von Hand oder vorausgewählt; der Teilnehmerpool zeigt
    /// ihre Plätze (#576).</summary>
    public event Action<int?>? RanglisteGewaehlt;

    // Die TwoWay-Bindung nullt die Auswahl transient, wenn die ItemsSource ausgetauscht wird.
    partial void OnAusgewaehlteRanglisteOptionChanged(RanglisteOption value)
    {
        if (value is null)
        {
            AusgewaehlteRanglisteOption = _keineRangliste;
            return;
        }
        RanglisteGewaehlt?.Invoke(value.Wert?.Id);
    }

    /// <summary>Die Rangliste, die beim Zeigen von <paramref name="detail"/> gilt: bei einer neu gezeigten Auslosung ihre
    /// Standard-Rangliste (siehe <see cref="Zeigen"/>), sonst die gewählte.</summary>
    public int? RanglisteIdFuer(Auslosung detail) =>
        _ranglisteVorausgewaehltFuerAuslosungId != detail.Id && detail.TurnierRunde?.StandardRanglisteId is int standard
            ? standard
            : AusgewaehlteRanglisteOption.Wert?.Id;

    /// <summary>Wählt die Standard-Rangliste von <paramref name="runde"/> vor (#349, seit #393 ein direkter Verweis).
    /// Ohne Vorgabe bleibt die bisherige Auswahl stehen. Liefert die gewählte Rangliste oder <c>null</c>.</summary>
    private Rangliste? StandardRanglisteVorauswaehlen(TurnierRunde? runde)
    {
        if (runde?.StandardRanglisteId is not int ranglisteId) return null;
        var rangliste = AlleRanglisten.FirstOrDefault(r => r.Id == ranglisteId);
        AusgewaehlteRanglisteOption = _ranglisteOptionen.FirstOrDefault(o => o.Wert == rangliste) ?? _keineRangliste;
        return rangliste;
    }

    // ── Füllstand ─────────────────────────────────────────────────────────────
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TeamsStatusText))]
    [NotifyPropertyChangedFor(nameof(TeamsVollstaendig))]
    private int _teamsZugewiesen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TeamsStatusText))]
    [NotifyPropertyChangedFor(nameof(TeamsVollstaendig))]
    private int _teamsBenoetigt;

    public bool TeamsVollstaendig => TeamsBenoetigt > 0 && TeamsZugewiesen == TeamsBenoetigt;

    public string TeamsStatusText => TeamsBenoetigt == 0
        ? $"{TeamsZugewiesen} Teams zugewiesen"
        : TeamsZugewiesen == TeamsBenoetigt
            ? $"✓  Alle {TeamsBenoetigt} Teams zugewiesen"
            : TeamsZugewiesen > TeamsBenoetigt
                ? $"⚠  {TeamsZugewiesen} Teams zugewiesen — {TeamsZugewiesen - TeamsBenoetigt} zu viel (Runde erwartet {TeamsBenoetigt})"
                : $"{TeamsZugewiesen} / {TeamsBenoetigt} Teams zugewiesen — noch {TeamsBenoetigt - TeamsZugewiesen} fehlen";

    // ── Vom Eltern-ViewModel aufgerufen ────────────────────────────────────────

    /// <summary>Einmalig beim Aktivieren der Seite und vor der Befüllung nach Standard-Rangliste (#349).</summary>
    public async Task RanglistenLadenAsync()
    {
        // Die Auswahl zeigt nur Namen; die Einträge lädt erst die Befüllung (#865)
        var ranglisten = await _ranglisteService.MannschaftsRanglistenOhneEintraegeAbrufenAsync();
        AlleRanglisten = new ObservableCollection<Rangliste>(ranglisten.OrderByDescending(r => r.Datum));
    }

    /// <summary>Ob die Töpfe der offenen Auslosung verändert werden dürfen (Detail offen, weder abgeschlossen noch
    /// abgebrochen).</summary>
    public bool Bearbeitbar { get; private set => SetProperty(ref field, value); }

    public void BearbeitbarSetzen(bool bearbeitbar)
    {
        Bearbeitbar = bearbeitbar;
        TopfLeerenCommand.NotifyCanExecuteChanged();
        LostoepfeAutomatischBefuellenCommand.NotifyCanExecuteChanged();
        AlleToepfeZuruecksetzenCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Solange der Teilnehmerpool seine Quoten nicht erfüllt, befüllt die Automatik nicht (#576). Von Hand
    /// zuordnen bleibt erlaubt.</summary>
    public void BefuellenSperren(bool gesperrt)
    {
        if (_befuellenGesperrt == gesperrt) return;
        _befuellenGesperrt = gesperrt;
        LostoepfeAutomatischBefuellenCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Turnierwechsel: Verfügbar-Liste und Filter zurücksetzen.</summary>
    public void Leeren()
    {
        VerfuegbareTeilnehmer.Clear();
        Filter.Zuruecksetzen();
        GefilterteTeilnehmerAbgleichen();
    }

    /// <summary>Gleicht Verfügbar-Liste und Lostöpfe mit dem geladenen Stand von <paramref name="detail"/> ab;
    /// <paramref name="alleTeilnehmer"/> sind alle für die Runde in Frage kommenden Teams,
    /// <paramref name="mannschaftsart"/> ist die Vorgabe aus dem Turnierkopf (bestimmt die angebotenen Filter).</summary>
    public void Zeigen(Auslosung detail, AuslosungsTeilnehmer alleTeilnehmer, MannschaftsartFilter mannschaftsart)
    {
        _qualifikanten = alleTeilnehmer.Qualifikanten;
        VerfuegbareAbgleichen(detail, alleTeilnehmer.Teilnehmer, mannschaftsart);
        LostoepfeAbgleichen(detail);

        TeamsZugewiesen = detail.Lostoepfe.SelectMany(l => l.Eintraege).Count();
        TeamsBenoetigt  = detail.TurnierRunde?.EingangsMannschaftsanzahl ?? 0;

        if (_ranglisteVorausgewaehltFuerAuslosungId != detail.Id)
        {
            _ranglisteVorausgewaehltFuerAuslosungId = detail.Id;
            StandardRanglisteVorauswaehlen(detail.TurnierRunde);
        }
    }

    /// <summary>Verfügbar ist, wer noch in keinem Lostopf liegt. Abgleich statt Neuanlage, damit Scrollposition
    /// und Auswahl erhalten bleiben (#388).</summary>
    private void VerfuegbareAbgleichen(Auslosung detail, IReadOnlyList<TeilnehmerAnzeige> alleTeilnehmer,
        MannschaftsartFilter mannschaftsart)
    {
        var eintraege = detail.Lostoepfe.SelectMany(l => l.Eintraege).ToList();
        var zugeordneteMannschaftIds = eintraege.Where(e => e.MannschaftId.HasValue).Select(e => e.MannschaftId!.Value).ToHashSet();
        var zugeordnetePlatzhalter   = eintraege.Where(e => e.PlatzhalterName != null).Select(e => e.PlatzhalterName!).ToHashSet();

        SammlungsAbgleich.Abgleichen(
            VerfuegbareTeilnehmer,
            alleTeilnehmer
                .Where(t => t.MannschaftId.HasValue
                    ? !zugeordneteMannschaftIds.Contains(t.MannschaftId.Value)
                    : !zugeordnetePlatzhalter.Contains(t.Name))
                .OrderBy(t => t.SortierName)
                .ToList(),
            TeilnehmerSchluessel,
            GleicherQualifikant);

        // Die Filteroptionen werden VOR der gefilterten Liste nachgezogen: fällt die gewählte Option weg, steht
        // der Filter schon wieder auf „Alle“, wenn die Liste abgeglichen wird.
        Filter.OptionenAbgleichen(mannschaftsart);
        GefilterteTeilnehmerAbgleichen();
    }

    /// <summary>Anzeigetext der Platzhalter in den Töpfen (#710); setzt die Auslosung mit ihrer Runde.</summary>
    public Func<string?, string?> PlatzhalterText { get; set; } = name => name;

    private void LostoepfeAbgleichen(Auslosung detail)
    {
        SammlungsAbgleich.Abgleichen(
            Lostoepfe,
            detail.Lostoepfe.Select(l => new LostopfViewModel
            {
                Id          = l.Id,
                Name        = l.Name,
                Reihenfolge = l.Reihenfolge
            }).ToList(),
            l => l.Id,
            (ist, soll) => ist.Name == soll.Name && ist.Reihenfolge == soll.Reihenfolge);
        foreach (var topf in Lostoepfe)
            SammlungsAbgleich.Abgleichen(
                topf.Teilnehmer,
                detail.Lostoepfe.First(l => l.Id == topf.Id).Eintraege
                    .OrderBy(e => e.Id)
                    .Select(e => TeilnehmerAnzeige.AusEintrag(e, _qualifikanten).MitPlatzhalterText(name => PlatzhalterText(name)))
                    .ToList(),
                t => t.EintragId,
                GleicherQualifikant);
        AlleToepfeZuruecksetzenCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Befüllt die Töpfe nach der Standard-Rangliste der Runde (#349). Läuft unter dem Schutz des
    /// Aufrufers. Liefert <c>false</c>, wenn die Runde keine Standard-Rangliste hat oder sie nicht mehr existiert. Ein
    /// Teilnehmerpool mit offenen Quoten lässt die Töpfe leer — was fehlt, zeigt der Pool (#576).</summary>
    public async Task<bool> NachStandardRanglisteBefuellenAsync()
    {
        if (StandardRanglisteVorauswaehlen(_kontext.AktuellesDetail?.TurnierRunde) is not { } rangliste) return false;
        if (!_befuellenGesperrt)
            await LostoepfeNachRanglisteBefuellenAsync(rangliste.Id);
        return true;
    }

    /// <summary>Nimmt Mannschaften aus ihren Töpfen — wer den Teilnehmerpool verlässt, verlässt auch seinen Topf (#576).</summary>
    public Task MannschaftenAusToepfenNehmenAsync(IReadOnlyCollection<int> mannschaftIds) =>
        mannschaftIds.Count == 0
            ? Task.CompletedTask
            : ToepfeAendernAsync(async detail =>
            {
                foreach (var topf in detail.Lostoepfe)
                    foreach (var eintrag in topf.Eintraege.Where(e => e.MannschaftId is int id && mannschaftIds.Contains(id)).ToList())
                        await _auslosungService.EintragAusLostopfEntfernenAsync(detail.Id, topf.Id, eintrag.Id);
            });

    // ── Töpfe von Hand befüllen und leeren ────────────────────────────────────

    /// <summary>Aufgerufen aus dem Drop-Handler des Codebehind (Drag&amp;Drop aus "Verfügbar" auf einen
    /// Lostopf, Precedent: <c>VorbelegungPage</c>).</summary>
    public Task TeilnehmerZuTopfHinzufuegenAsync(int topfId, TeilnehmerAnzeige teilnehmer)
        => TeilnehmerZuTopfHinzufuegenAsync(topfId, [teilnehmer]);

    /// <summary>Mehrfachselektions-Variante (Issue #28-Muster aus dem WPF-Original: eine Liste statt eines
    /// einzelnen Teilnehmers deckt Einzel- UND Mehrfachauswahl uniform ab) — aufgerufen aus dem
    /// Rechtsklick-Kontextmenü sowie dem Mehrfach-Drag&amp;Drop im Codebehind. Ein gemeinsamer Reload am Ende
    /// statt pro Teilnehmer, damit die UI nicht mehrfach kurz aufflackert.</summary>
    public Task TeilnehmerZuTopfHinzufuegenAsync(int topfId, IReadOnlyList<TeilnehmerAnzeige> teilnehmer) =>
        teilnehmer.Count == 0
            ? Task.CompletedTask
            : ToepfeAendernAsync(async detail =>
            {
                foreach (var t in teilnehmer)
                    await _auslosungService.InTopfLegenAsync(detail.Id, topfId, t);
            });

    /// <summary>Rechtsklick-Kontextmenü in einem Lostopf: Eintrag/Einträge zurück in "Verfügbar".</summary>
    public Task TeilnehmerAusTopfEntfernenAsync(int topfId, int eintragId)
        => TeilnehmerAusTopfEntfernenAsync(topfId, [eintragId]);

    /// <summary>Mehrfachselektions-Variante, siehe <see cref="TeilnehmerZuTopfHinzufuegenAsync(int, IReadOnlyList{TeilnehmerAnzeige})"/>.</summary>
    public Task TeilnehmerAusTopfEntfernenAsync(int topfId, IReadOnlyList<int> eintragIds) =>
        eintragIds.Count == 0
            ? Task.CompletedTask
            : ToepfeAendernAsync(async detail =>
            {
                foreach (var eintragId in eintragIds)
                    await _auslosungService.EintragAusLostopfEntfernenAsync(detail.Id, topfId, eintragId);
            });

    /// <summary>Doppelklick in „Verfügbar“: in den ersten Lostopf.</summary>
    public Task InErstenTopfAsync(IReadOnlyList<TeilnehmerAnzeige> teilnehmer) =>
        Lostoepfe.OrderBy(l => l.Reihenfolge).FirstOrDefault() is { } topf
            ? TeilnehmerZuTopfHinzufuegenAsync(topf.Id, teilnehmer)
            : Task.CompletedTask;

    /// <summary>Verschiebt zwischen der Verfügbar-Liste (<c>null</c>) und den Töpfen: Ziehen, Zielzeile und „×“ der
    /// Web-Oberfläche (#801).</summary>
    public Task VerschiebenAsync(IReadOnlyList<TeilnehmerAnzeige> teilnehmer, int? vonTopfId, int? nachTopfId)
    {
        if (!Bearbeitbar) return Task.CompletedTask;
        if (nachTopfId is { } nach) return TeilnehmerZuTopfVerschiebenAsync(teilnehmer, vonTopfId, nach);
        return vonTopfId is { } von
            ? TeilnehmerAusTopfEntfernenAsync(von, [.. teilnehmer.Select(t => t.EintragId)])
            : Task.CompletedTask;
    }

    /// <summary>Drag&amp;Drop aus einem Lostopf in einen anderen (Codebehind) —
    /// <see cref="TeilnehmerZuTopfHinzufuegenAsync(int, IReadOnlyList{TeilnehmerAnzeige})"/> allein reicht nicht:
    /// <c>MannschaftZuLostopfHinzufuegenAsync</c> lehnt eine bereits einem Lostopf zugeordnete Mannschaft ab, der
    /// Quell-Lostopf muss also zuerst geleert werden.</summary>
    public Task TeilnehmerZuTopfVerschiebenAsync(IReadOnlyList<TeilnehmerAnzeige> teilnehmer, int? vonTopfId, int nachTopfId) =>
        teilnehmer.Count == 0 || vonTopfId == nachTopfId
            ? Task.CompletedTask
            : ToepfeAendernAsync(async detail =>
            {
                foreach (var t in teilnehmer)
                {
                    if (vonTopfId.HasValue)
                        await _auslosungService.EintragAusLostopfEntfernenAsync(detail.Id, vonTopfId.Value, t.EintragId);
                    await _auslosungService.InTopfLegenAsync(detail.Id, nachTopfId, t);
                }
            });

    [RelayCommand(CanExecute = nameof(KannTopfLeeren))]
    private Task TopfLeeren(LostopfViewModel topf) =>
        ToepfeAendernAsync(detail => _auslosungService.LostopfLeerenAsync(detail.Id, topf.Id));

    [RelayCommand(CanExecute = nameof(KannAlleToepfeZuruecksetzen))]
    private async Task AlleToepfeZuruecksetzen()
    {
        if (_kontext.AktuellesDetail is null) return;
        var bestaetigt = await _dialogService.BestaetigenAsync(
            "Töpfe zurücksetzen", "Alle Töpfe leeren und alle Teams zurück in die Verfügbar-Liste?");
        if (!bestaetigt) return;

        await ToepfeAendernAsync(detail => _auslosungService.AlleToepfeZuruecksetzenAsync(detail.Id));
    }

    /// <summary>Gemeinsamer Rahmen aller Topf-Änderungen von Hand: Schutz des geteilten DbContext betreten, auf der
    /// DANN offenen Auslosung arbeiten (hinter einem Turnier- oder Reiterwechsel gibt es keine mehr, #413), das
    /// Detail neu laden und Fehler in die Fehlermeldung des Reiters schreiben.</summary>
    private async Task ToepfeAendernAsync(Func<Auslosung, Task> aenderung)
    {
        using var schutz = await _kontext.DbContextSchutz.BetretenAsync();
        if (_kontext.AktuellesDetail is not { } detail) return;
        _kontext.FehlerMelden(null);
        try
        {
            await aenderung(detail);
            await _kontext.DetailNeuLadenAsync(detail.Id);
        }
        catch (Exception ex) { await _kontext.AusnahmeMeldenAsync(ex); }
    }

    // ── Töpfe nach Rangliste befüllen (#119) ──────────────────────────────────

    /// <summary>Befüllt die Töpfe nach der ausgewählten Rangliste, siehe <see cref="LostopfBefuellung"/>.</summary>
    [RelayCommand(CanExecute = nameof(KannLostoepfeAutomatischBefuellen))]
    private async Task LostoepfeAutomatischBefuellen()
    {
        using var schutz = await _kontext.DbContextSchutz.BetretenAsync();
        if (_kontext.AktuellesDetail is null) return;
        _kontext.FehlerMelden(null);

        var ausgewaehlteRangliste = AusgewaehlteRanglisteOption.Wert;
        if (ausgewaehlteRangliste is null)
        {
            _kontext.FehlerMelden("Bitte zuerst eine Rangliste auswählen.");
            return;
        }

        try { await LostoepfeNachRanglisteBefuellenAsync(ausgewaehlteRangliste.Id); }
        catch (Exception ex) { await _kontext.AusnahmeMeldenAsync(ex); }
    }

    /// <summary>Kern von <see cref="LostoepfeAutomatischBefuellen"/>, auch beim Anlegen einer Auslosung mit
    /// Standard-Rangliste genutzt (#349). Setzt ein geladenes Detail voraus und läuft unter dem Schutz des
    /// Aufrufers; die Befüllung selbst steckt in <see cref="LostopfBefuellung"/>.</summary>
    private async Task LostoepfeNachRanglisteBefuellenAsync(int ranglisteId)
    {
        if (_kontext.AktuellesDetail is not { } detail) return;
        _kontext.BefuellungLaeuft(true);
        try
        {
            if (await _befuellung.NachRanglisteBefuellenAsync(detail, ranglisteId, [.. VerfuegbareTeilnehmer]) is { } fehler)
            {
                _kontext.FehlerMelden(fehler);
                return;
            }
            await _kontext.DetailNeuLadenAsync(detail.Id);
        }
        finally { _kontext.BefuellungLaeuft(false); }
    }

    private bool KannTopfLeeren()                    => Bearbeitbar;
    private bool KannLostoepfeAutomatischBefuellen() => Bearbeitbar && !_befuellenGesperrt;
    // Auch von Hand geleerte Töpfe lassen sich auf ein Raster zurücksetzen (#468).
    private bool KannAlleToepfeZuruecksetzen()       => Bearbeitbar &&
        (Lostoepfe.Any(l => l.Teilnehmer.Count > 0) ||
         _kontext.AktuellesDetail is { } detail && Topfraster.Wirksam(detail.TurnierRunde, detail.Auslosungsart) is not null);
}
