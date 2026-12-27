using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Helpers;
using System.Collections.ObjectModel;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Die Liste „Turnier – Rolle“ beim Benutzer und „Benutzer – Rolle“ im Turnierteam (#847): dieselben Daten von zwei
/// Seiten. Rolle ändern, entfernen und hinzufügen speichern sofort.
/// <para><see cref="AmBenutzerAsync"/> und <see cref="AmTurnierAsync"/> laden ohne eigenen Schutz: Der Aufrufer hält
/// <see cref="DbContextSchutz"/> schon (nicht wiedereintrittsfähig).</para></summary>
public partial class ZuordnungslisteViewModel : ObservableObject
{
    private readonly TurnierzuordnungService _service;
    private readonly IAktuellerBenutzer _benutzer;
    private Quelle? _quelle;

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
        (ids, rolle) => _service.ZuordnenAsync([benutzerId], ids, rolle),
        (turnierId, rolle) => _service.ZuordnenAsync([benutzerId], [turnierId], rolle),
        turnierId => _service.EntfernenAsync(benutzerId, turnierId),
        aktiv,
        RollenOption.Alle));

    public Task AmTurnierAsync(int turnierId) => ZeigenAsync(new(
        async () => [.. (await _service.TeamAbrufenAsync(turnierId)).Select(m => new Eintrag(
            m.BenutzerId, $"{m.Name} #{m.BenutzerId}{(m.Deaktiviert ? " (deaktiviert)" : "")}", m.Gruppe, !m.Deaktiviert))],
        async () => [.. (await _service.WaehlbareBenutzerAbrufenAsync(turnierId)).Select(b => (b.Id, $"{b.Name} #{b.Id}"))],
        (ids, rolle) => _service.ZuordnenAsync(ids, [turnierId], rolle),
        (benutzerId, rolle) => _service.ZuordnenAsync([benutzerId], [turnierId], rolle),
        benutzerId => _service.EntfernenAsync(benutzerId, turnierId),
        NimmtAuf: true,
        _benutzer.Aktuell.Darf(Berechtigung.TurnierleitungZuordnen, turnierId)
            ? RollenOption.Alle
            : RollenOption.OhneTurnierleitung));

    public void Leeren()
    {
        _quelle = null;
        Fehlermeldung = null;
        Zugeordnete = [];
        Kandidaten = [];
        ZustandMelden();
    }

    private async Task ZeigenAsync(Quelle quelle)
    {
        _quelle = quelle;
        Fehlermeldung = null;
        Kandidaten = [];
        await LadenAsync(quelle);
    }

    private async Task LadenAsync(Quelle quelle)
    {
        var eintraege = await quelle.Zugeordnete();
        var waehlbare = await quelle.Waehlbare();
        // Inzwischen zeigt die Liste etwas anderes
        if (!ReferenceEquals(quelle, _quelle)) return;

        var angehakt = Kandidaten.Where(k => k.IstAngehakt).Select(k => k.Id).ToHashSet();
        Zugeordnete = new(eintraege.Select(e => Zeile(e, quelle.Rollen)));
        Kandidaten = new(waehlbare.Select(w => Kandidat(w.Id, w.Name, angehakt.Contains(w.Id))));
        ZustandMelden();
    }

    /// <summary>Wessen Gruppe man nicht vergeben darf, den kann man auch nicht ändern oder entfernen (#659).</summary>
    private ZuordnungZeile Zeile(Eintrag eintrag, IReadOnlyList<RollenOption> vergebbar)
    {
        var rolle = RollenOption.Von(eintrag.Gruppe);
        bool vergibt = vergebbar.Contains(rolle);
        bool aenderbar = vergibt && eintrag.IstAenderbar;
        var rechte = new ZeilenRechte(aenderbar ? vergebbar : RollenOption.Alle, aenderbar, IstEntfernbar: vergibt);
        return new ZuordnungZeile(eintrag.Id, eintrag.Bezeichnung, rolle, rechte, zeile => _ = RolleSpeichernAsync(zeile));
    }

    private ZuordnungsKandidat Kandidat(int id, string bezeichnung, bool angehakt)
    {
        var kandidat = new ZuordnungsKandidat(id, bezeichnung) { IstAngehakt = angehakt };
        kandidat.PropertyChanged += (_, _) => HinzufuegenCommand.NotifyCanExecuteChanged();
        return kandidat;
    }

    private Task RolleSpeichernAsync(ZuordnungZeile zeile)
    {
        // Die Rolle gleich festhalten: Läuft noch ein Speichern, lädt es die Liste vorher neu
        var rolle = zeile.Rolle!.Wert;
        return AendernAsync(quelle => quelle.RolleSpeichern(zeile.Id, rolle));
    }

    [RelayCommand(CanExecute = nameof(KannHinzufuegen))]
    private Task Hinzufuegen()
    {
        int[] ids = [.. Kandidaten.Where(k => k.IstAngehakt).Select(k => k.Id)];
        var rolle = _neueRolle.Wert;
        return AendernAsync(quelle => quelle.Zuordnen(ids, rolle));
    }

    [RelayCommand]
    private Task Entfernen(ZuordnungZeile? zeile) =>
        zeile is null ? Task.CompletedTask : AendernAsync(quelle => quelle.Entfernen(zeile.Id));

    private bool KannHinzufuegen() => Kandidaten.Any(k => k.IstAngehakt);

    private async Task AendernAsync(Func<Quelle, Task> aendern)
    {
        if (_quelle is not { } quelle) return;
        using var schutz = await DbContextSchutz.BetretenAsync();
        if (!ReferenceEquals(quelle, _quelle)) return;
        Fehlermeldung = null;
        try
        {
            await aendern(quelle);
        }
        catch (Exception ex)
        {
            Fehlermeldung = ex.Message;
        }

        // Auch nach einem Fehler: Die Liste zeigt, was gespeichert ist
        try
        {
            await LadenAsync(quelle);
        }
        catch (Exception ex)
        {
            Fehlermeldung = ex.Message;
        }
    }

    private void ZustandMelden()
    {
        OnPropertyChanged(nameof(IstBelegt));
        OnPropertyChanged(nameof(Rollen));
        OnPropertyChanged(nameof(HervorgehobeneGruppe));
        OnPropertyChanged(nameof(HatKeineZuordnung));
        OnPropertyChanged(nameof(ZeigtHinzufuegen));
        OnPropertyChanged(nameof(HatKeineKandidaten));
        HinzufuegenCommand.NotifyCanExecuteChanged();
    }

    private static string Turniername(string name, string saisonOderJahr) => $"{name} {saisonOderJahr}".TrimEnd();

    private sealed record Eintrag(int Id, string Bezeichnung, Benutzergruppe Gruppe, bool IstAenderbar);

    /// <summary>Woher die Liste kommt und wohin ihre Änderungen gehen.</summary>
    private sealed record Quelle(
        Func<Task<IReadOnlyList<Eintrag>>> Zugeordnete,
        Func<Task<IReadOnlyList<(int Id, string Name)>>> Waehlbare,
        Func<IReadOnlyCollection<int>, Benutzergruppe, Task> Zuordnen,
        Func<int, Benutzergruppe, Task> RolleSpeichern,
        Func<int, Task> Entfernen,
        bool NimmtAuf,
        IReadOnlyList<RollenOption> Rollen);
}
