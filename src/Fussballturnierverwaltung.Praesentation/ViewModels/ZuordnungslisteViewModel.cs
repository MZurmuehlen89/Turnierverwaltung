using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Helpers;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Die Liste „Turnier – Rolle“ beim Benutzer und „Benutzer – Rolle“ im Turnierteam (#847): dieselben Daten von zwei
/// Seiten. Rolle ändern, entfernen und hinzufügen ändern nur diese Arbeitskopie, erst
/// <see cref="AenderungenSpeichernAsync"/> schreibt sie (#859).
/// <para><see cref="AmBenutzerAsync"/>, <see cref="AmTurnierAsync"/>, <see cref="AenderungenSpeichernAsync"/> und
/// <see cref="VerwerfenAsync"/> laufen ohne eigenen Schutz: Der Aufrufer hält
/// <see cref="DbContextSchutz"/> schon (nicht wiedereintrittsfähig).</para></summary>
public partial class ZuordnungslisteViewModel : ObservableObject
{
    private readonly TurnierzuordnungService _service;
    private readonly IAktuellerBenutzer _benutzer;
    private static readonly StringComparer _namen = StringComparer.Create(CultureInfo.GetCultureInfo("de-DE"), ignoreCase: false);
    private Quelle? _quelle;
    // Stand der Datenbank beim letzten Laden: Ungespeichert ist, was davon abweicht
    private Dictionary<int, Benutzergruppe> _gespeichert = [];
    // Wer sich nach dem Entfernen wieder hinzufügen lässt
    private HashSet<int> _aktive = [];

    [ObservableProperty] private ObservableCollection<ZuordnungZeile> _zugeordnete = [];
    [ObservableProperty] private ObservableCollection<ZuordnungsKandidat> _kandidaten = [];
    [ObservableProperty] private string? _fehlermeldung;
    private RollenOption _neueRolle = RollenOption.Von(Benutzergruppe.Zuschauer);

    public ZuordnungslisteViewModel(TurnierzuordnungService service, IAktuellerBenutzer benutzer)
    {
        _service = service;
        _benutzer = benutzer;
    }

    /// <summary>Teilen sich Seite und Liste einen DbContext, teilen sie auch den Schutz.</summary>
    public DbContextReentrancySchutz DbContextSchutz { get; set; } = new();

    /// <summary>Die Rollen, die sich hier vergeben lassen.</summary>
    public IReadOnlyList<RollenOption> Rollen => _quelle?.Rollen ?? RollenOption.Alle;

    /// <summary>Gemeinsame Rolle für alle angehakten.</summary>
    public RollenOption? NeueRolle
    {
        get => _neueRolle;
        set
        {
            if (value is null) OberflaechenTakt.Einreihen(() => OnPropertyChanged());
            else if (SetProperty(ref _neueRolle, value)) OnPropertyChanged(nameof(HervorgehobeneGruppe));
        }
    }

    /// <summary>Die Spalte der Rechte-Übersicht, die zur gewählten Rolle gehört (#659).</summary>
    public Benutzergruppe? HervorgehobeneGruppe => ZeigtHinzufuegen ? _neueRolle.Wert : null;

    /// <summary>Zeigt die Liste gerade die Zuordnungen von jemandem?</summary>
    public bool IstBelegt => _quelle is not null;

    public bool HatKeineZuordnung => _quelle is not null && Zugeordnete.Count == 0;

    /// <summary>Weicht die Liste von dem ab, was gespeichert ist?</summary>
    public bool HatAenderungen => _quelle is not null && Abweichungen().Any();

    /// <summary>Steht in der Datenbank noch eine Zuordnung, auch wenn die Liste sie schon entfernt zeigt?</summary>
    public bool HatGespeicherteZuordnung => _gespeichert.Count > 0;

    /// <summary>Deaktivierten lässt sich nichts hinzufügen.</summary>
    public bool ZeigtHinzufuegen => _quelle is { NimmtAuf: true };

    public bool HatKeineKandidaten => ZeigtHinzufuegen && Kandidaten.Count == 0;

    public Task AmBenutzerAsync(int benutzerId, bool aktiv) => ZeigenAsync(new(
        async () => [.. (await _service.TurniereAbrufenAsync(benutzerId)).Select(t => new Eintrag(
            t.TurnierId, Turniername(t.Name, t.SaisonOderJahr), t.Gruppe, aktiv))],
        async () => aktiv
            ? [.. (await _service.WaehlbareTurniereAbrufenAsync(benutzerId)).Select(
                t => (t.Id, Turniername(t.Name, t.SaisonOderJahr)))]
            : [],
        (turnierId, gruppe, bisher) => new(benutzerId, turnierId, gruppe, bisher),
        aktiv,
        RollenOption.Alle));

    public Task AmTurnierAsync(int turnierId) => ZeigenAsync(new(
        async () => [.. (await _service.TeamAbrufenAsync(turnierId)).Select(m => new Eintrag(
            m.BenutzerId, $"{m.Name} #{m.BenutzerId}{(m.Deaktiviert ? " (deaktiviert)" : "")}", m.Gruppe, !m.Deaktiviert))],
        async () => [.. (await _service.WaehlbareBenutzerAbrufenAsync(turnierId)).Select(b => (b.Id, $"{b.Name} #{b.Id}"))],
        (benutzerId, gruppe, bisher) => new(benutzerId, turnierId, gruppe, bisher),
        NimmtAuf: true,
        _benutzer.Aktuell.Darf(Berechtigung.TurnierleitungZuordnen, turnierId)
            ? RollenOption.Alle
            : RollenOption.OhneTurnierleitung));

    public void Leeren()
    {
        _quelle = null;
        Fehlermeldung = null;
        Vergessen();
        ZustandMelden();
    }

    /// <summary>Schreibt die Abweichungen in einem Zug und lädt neu. Scheitert das, fliegt die Ausnahme und die Liste
    /// bleibt, wie sie ist.</summary>
    public async Task AenderungenSpeichernAsync()
    {
        if (_quelle is not { } quelle || !HatAenderungen) return;
        Fehlermeldung = null;
        await _service.AendernAsync([.. Abweichungen().Select(a => quelle.Aenderung(a.Id, a.Gruppe, Gespeichert(a.Id)))]);
        await LadenAsync(quelle);
    }

    /// <summary>Zurück zum gespeicherten Stand, frisch gelesen.</summary>
    public async Task VerwerfenAsync()
    {
        if (_quelle is not { } quelle) return;
        Fehlermeldung = null;
        Kandidaten = [];
        await LadenAsync(quelle);
    }

    private IEnumerable<(int Id, Benutzergruppe? Gruppe)> Abweichungen()
    {
        var gezeigte = Zugeordnete.ToDictionary(z => z.Id, z => z.Rolle!.Wert);
        var gesetzte = gezeigte
            .Where(z => !_gespeichert.TryGetValue(z.Key, out var bisher) || bisher != z.Value)
            .Select(z => (z.Key, (Benutzergruppe?)z.Value));
        return gesetzte.Concat(_gespeichert.Keys.Where(id => !gezeigte.ContainsKey(id)).Select(id => (id, (Benutzergruppe?)null)));
    }

    private Benutzergruppe? Gespeichert(int id) => _gespeichert.TryGetValue(id, out var gruppe) ? gruppe : null;

    private async Task ZeigenAsync(Quelle quelle)
    {
        _quelle = quelle;
        Fehlermeldung = null;
        Vergessen();
        await LadenAsync(quelle);
    }

    private void Vergessen()
    {
        _gespeichert = [];
        _aktive = [];
        Zugeordnete = [];
        Kandidaten = [];
    }

    private async Task LadenAsync(Quelle quelle)
    {
        var eintraege = await quelle.Zugeordnete();
        var waehlbare = await quelle.Waehlbare();
        // Inzwischen zeigt die Liste etwas anderes
        if (!ReferenceEquals(quelle, _quelle)) return;

        var angehakt = Kandidaten.Where(k => k.IstAngehakt).Select(k => k.Id).ToHashSet();
        _gespeichert = eintraege.ToDictionary(e => e.Id, e => e.Gruppe);
        _aktive = [.. eintraege.Where(e => e.IstAktiv).Select(e => e.Id)];
        Zugeordnete = new(eintraege.Select(e => Zeile(e, quelle.Rollen)));
        Kandidaten = new(waehlbare.Select(w => Kandidat(w.Id, w.Name, angehakt.Contains(w.Id))));
        ZustandMelden();
    }

    /// <summary>Wessen Gruppe man nicht vergeben darf, den kann man auch nicht ändern oder entfernen (#659).</summary>
    private ZuordnungZeile Zeile(Eintrag eintrag, IReadOnlyList<RollenOption> vergebbar)
    {
        var rolle = RollenOption.Von(eintrag.Gruppe);
        bool vergibt = vergebbar.Contains(rolle);
        bool aenderbar = vergibt && eintrag.IstAktiv;
        var rechte = new ZeilenRechte(aenderbar ? vergebbar : RollenOption.Alle, aenderbar, IstEntfernbar: vergibt);
        return new ZuordnungZeile(eintrag.Id, eintrag.Bezeichnung, rolle, rechte, _ => OnPropertyChanged(nameof(HatAenderungen)));
    }

    private ZuordnungsKandidat Kandidat(int id, string bezeichnung, bool angehakt)
    {
        var kandidat = new ZuordnungsKandidat(id, bezeichnung) { IstAngehakt = angehakt };
        kandidat.PropertyChanged += (_, _) => HinzufuegenCommand.NotifyCanExecuteChanged();
        return kandidat;
    }

    [RelayCommand(CanExecute = nameof(KannHinzufuegen))]
    private void Hinzufuegen()
    {
        if (_quelle is not { } quelle) return;
        Fehlermeldung = null;
        foreach (var kandidat in Kandidaten.Where(k => k.IstAngehakt).ToList())
        {
            Kandidaten.Remove(kandidat);
            _aktive.Add(kandidat.Id);
            var eintrag = new Eintrag(kandidat.Id, kandidat.Bezeichnung, _neueRolle.Wert, IstAktiv: true);
            Einsortieren(Zugeordnete, Zeile(eintrag, quelle.Rollen), z => z.Bezeichnung);
        }
        ZustandMelden();
    }

    [RelayCommand]
    private void Entfernen(ZuordnungZeile? zeile)
    {
        if (zeile is not { IstEntfernbar: true } || !Zugeordnete.Remove(zeile)) return;
        Fehlermeldung = null;
        if (ZeigtHinzufuegen && _aktive.Contains(zeile.Id))
            Einsortieren(Kandidaten, Kandidat(zeile.Id, zeile.Bezeichnung, angehakt: false), k => k.Bezeichnung);
        ZustandMelden();
    }

    private static void Einsortieren<T>(ObservableCollection<T> liste, T neu, Func<T, string> name)
    {
        int stelle = 0;
        while (stelle < liste.Count && _namen.Compare(name(liste[stelle]), name(neu)) <= 0) stelle++;
        liste.Insert(stelle, neu);
    }

    private bool KannHinzufuegen() => Kandidaten.Any(k => k.IstAngehakt);

    private void ZustandMelden()
    {
        OnPropertyChanged(nameof(IstBelegt));
        OnPropertyChanged(nameof(Rollen));
        OnPropertyChanged(nameof(HervorgehobeneGruppe));
        OnPropertyChanged(nameof(HatKeineZuordnung));
        OnPropertyChanged(nameof(ZeigtHinzufuegen));
        OnPropertyChanged(nameof(HatKeineKandidaten));
        OnPropertyChanged(nameof(HatGespeicherteZuordnung));
        OnPropertyChanged(nameof(HatAenderungen));
        HinzufuegenCommand.NotifyCanExecuteChanged();
    }

    private static string Turniername(string name, string saisonOderJahr) => $"{name} {saisonOderJahr}".TrimEnd();

    private sealed record Eintrag(int Id, string Bezeichnung, Benutzergruppe Gruppe, bool IstAktiv);

    /// <summary>Woher die Liste kommt und wohin ihre Änderungen gehen.</summary>
    private sealed record Quelle(
        Func<Task<IReadOnlyList<Eintrag>>> Zugeordnete,
        Func<Task<IReadOnlyList<(int Id, string Name)>>> Waehlbare,
        Func<int, Benutzergruppe?, Benutzergruppe?, Zuordnungsaenderung> Aenderung,
        bool NimmtAuf,
        IReadOnlyList<RollenOption> Rollen);
}
