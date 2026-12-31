using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Konflikte;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Die Meldung „Anna hat um 14:32 bereits 2:1 eingetragen“ mit „Neu laden“ und, wo es erlaubt ist, „Trotzdem
/// speichern“ (#656). Die Eingabe bleibt stehen, bis der Nutzer sich entscheidet.</summary>
public partial class KonfliktViewModel : ObservableObject
{
    private readonly ProtokollService _protokoll;
    private Func<Task> _neuLaden = () => Task.CompletedTask;
    private Func<Spielstand, Task>? _trotzdemSpeichern;
    private Spielstand? _aktuell;

    public KonfliktViewModel(ProtokollService protokoll)
    {
        _protokoll = protokoll;
        NeuLadenBefehl = new AsyncRelayCommand(() => _neuLaden());
        TrotzdemSpeichernBefehl = new AsyncRelayCommand(() => _trotzdemSpeichern!(_aktuell!), () => KannTrotzdemSpeichern);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstOffen))]
    [NotifyPropertyChangedFor(nameof(KannTrotzdemSpeichern))]
    [NotifyCanExecuteChangedFor(nameof(TrotzdemSpeichernBefehl))]
    private string? _text;

    public bool IstOffen => Text is not null;
    public bool KannTrotzdemSpeichern => IstOffen && _trotzdemSpeichern is not null && _aktuell is not null;

    public IAsyncRelayCommand NeuLadenBefehl { get; }
    public IAsyncRelayCommand TrotzdemSpeichernBefehl { get; }

    /// <param name="trotzdemSpeichern">Bekommt den gemeldeten Stand: Hat danach wieder jemand gespeichert, ist auch das ein
    /// Konflikt. Null, wo Überschreiben zu viel mitnähme.</param>
    public void Einrichten(Func<Task> neuLaden, Func<Spielstand, Task>? trotzdemSpeichern = null) =>
        (_neuLaden, _trotzdemSpeichern) = (neuLaden, trotzdemSpeichern);

    /// <param name="folge">Was deshalb nicht gespeichert ist, z. B. „Deine Eingabe ist nicht gespeichert.“; leer, wenn
    /// nichts verloren geht.</param>
    public async Task ZeigenAsync(Konflikt konflikt, string folge = "")
    {
        var text = $"{await BeschreibenAsync(konflikt)} {folge}".TrimEnd();
        // Derselbe Wortlaut ein zweites Mal muss den neuen Stand trotzdem übernehmen.
        Schliessen();
        _aktuell = konflikt.Aktuell;
        Text = text;
    }

    public void Schliessen() => Text = null;

    /// <summary>In Turnierkopf und Runden, die als ein Stand gelten.</summary>
    public Task TurnierZeigenAsync(Konflikt konflikt) => ZeigenAsync(konflikt, "Deine Änderungen sind nicht gespeichert.");

    // ── Wortlaut ──────────────────────────────────────────────────────────────

    /// <summary>Ein Satz ohne Knöpfe, für Stellen, die den neuen Stand schon zeigen.</summary>
    public async Task<string> BeschreibenAsync(Konflikt konflikt)
    {
        var wer = konflikt.VonNummer is { } nummer
            ? (await _protokoll.NamenAbrufenAsync()).GetValueOrDefault(nummer, Anmeldeeintrag.AnonymerName(nummer))
            : null;
        return konflikt switch
        {
            { Gegenstand: Konfliktgegenstand.Spiel, Geloescht: true } => "Das Spiel gibt es nicht mehr.",
            { Gegenstand: Konfliktgegenstand.Spiel }                  => $"Die Paarung hat sich inzwischen geändert: {konflikt.Stand}.",
            { Geloescht: true }                                       => $"{Gross(Gegenstand(konflikt))} wurde inzwischen gelöscht.",
            { Gegenstand: Konfliktgegenstand.Ergebnis }               => wer is null
                ? $"Inzwischen ist {konflikt.Stand} eingetragen."
                : $"{wer} hat {Zeit(konflikt.Am)} bereits {konflikt.Stand} eingetragen.",
            _ => wer is null
                ? $"{Gross(Gegenstand(konflikt))} wurde inzwischen geändert."
                : $"{wer} hat {Gegenstand(konflikt)} {Zeit(konflikt.Am)} geändert."
        };
    }

    private static string Gegenstand(Konflikt konflikt) => konflikt.Gegenstand switch
    {
        Konfliktgegenstand.Ergebnis  => "das Ergebnis",
        Konfliktgegenstand.Auslosung => "diese Auslosung",
        _                            => "dieses Turnier"
    };

    private static string Gross(string text) => char.ToUpper(text[0]) + text[1..];

    /// <summary>In Ortszeit, das Datum nur, wenn es nicht heute war.</summary>
    private static string Zeit(DateTime? amUtc)
    {
        if (amUtc is not { } am) return "inzwischen";
        var zeit = DateTime.SpecifyKind(am, DateTimeKind.Utc).ToLocalTime();
        return zeit.Date == DateTime.Today ? $"um {zeit:HH:mm}" : $"am {zeit:dd.MM.yyyy} um {zeit:HH:mm}";
    }
}
