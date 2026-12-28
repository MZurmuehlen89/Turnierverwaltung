using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using System.ComponentModel;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Formular eines Benutzers (#847): Name, App-Administrator und die freiwillige Frist in Ortszeit, gespeichert wird
/// UTC.</summary>
public partial class BenutzerFormularViewModel(BenutzerkontoValidator validator, TimeProvider zeit) : ObservableObject
{
    private static readonly HashSet<string> _felder =
        [
            nameof(Name), nameof(FristDatum), nameof(FristUhrzeit), nameof(FristDatumUnlesbar), nameof(FristUhrzeitUnlesbar),
            nameof(IstAppAdministrator)
        ];

    private int _fuelltGerade;
    private DateTime? _geladeneFrist;
    private (DateOnly Tag, TimeSpan? Uhrzeit) _geladeneAnzeige;

    [ObservableProperty] private bool _aktiv;
    [ObservableProperty] private bool _istNeu;
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private bool _istAppAdministrator;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FristEntfernenCommand))]
    private DateTimeOffset? _fristDatum;

    /// <summary>Uhrzeit in Stunden und Minuten.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FristEntfernenCommand))]
    private TimeSpan? _fristUhrzeit;

    /// <summary>Im Browser getippt, aber kein Datum bzw. keine Uhrzeit; die WinUI lässt das nicht zu.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FristEntfernenCommand))]
    private bool _fristDatumUnlesbar;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FristEntfernenCommand))]
    private bool _fristUhrzeitUnlesbar;

    /// <summary>Zählt jedes Neufüllen: Die Web-Felder behalten sonst Getipptes, wenn sich ihr Wert nicht ändert.</summary>
    public int Stand { get; private set; }

    /// <summary>Live-Prüfung mit demselben Validator wie beim Speichern (#602).</summary>
    [ObservableProperty] private IReadOnlyList<Feldfehler> _fehler = [];

    public bool KannSpeichern => Aktiv && IsDirty && Fehler.Count == 0;

    public void Leeren()
    {
        Fuellen(() =>
        {
            Aktiv = IstNeu = IstAppAdministrator = false;
            Name = "";
            FristDatum = null;
            FristUhrzeit = null;
            _geladeneFrist = null;
        });
        IsDirty = false;
    }

    /// <summary>Leeres Formular für einen neuen Benutzer, ohne Frist; er ist von Anfang an ungespeichert.</summary>
    public void Neu() => Fuellen(new(""), neu: true);

    public void Zeigen(BenutzerkontoEingabe gespeichert) => Fuellen(gespeichert, neu: false);

    private void Fuellen(BenutzerkontoEingabe eingabe, bool neu)
    {
        DateTime? ortszeit = eingabe.GueltigBis is { } frist ? Ortszeit(frist) : null;
        Fuellen(() =>
        {
            Aktiv = true;
            IstNeu = neu;
            Name = eingabe.Name;
            IstAppAdministrator = eingabe.IstAppAdministrator;
            FristDatum = ortszeit is { } zeitpunkt ? new DateTimeOffset(zeitpunkt.Date) : null;
            FristUhrzeit = ortszeit is { } uhr ? new TimeSpan(uhr.Hour, uhr.Minute, 0) : null;
            _geladeneFrist = eingabe.GueltigBis;
            _geladeneAnzeige = (ortszeit is { } geladen ? DateOnly.FromDateTime(geladen) : default, FristUhrzeit);
        });
        IsDirty = neu;
    }

    private void Fuellen(Action aktion)
    {
        _fuelltGerade++;
        Stand++;
        try
        {
            FristDatumUnlesbar = FristUhrzeitUnlesbar = false;
            aktion();
        }
        finally
        {
            _fuelltGerade--;
        }
        Pruefen();
    }

    public DateTime Ortszeit(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, zeit.LocalTimeZone);

    /// <summary>Beides leeren heißt unbefristet.</summary>
    [RelayCommand(CanExecute = nameof(HatFrist))]
    private void FristEntfernen()
    {
        Stand++;
        FristDatumUnlesbar = FristUhrzeitUnlesbar = false;
        FristDatum = null;
        FristUhrzeit = null;
    }

    private bool HatFrist() => FristDatum is not null || FristUhrzeit is not null || HatUnlesbares;

    private bool HatUnlesbares => FristDatumUnlesbar || FristUhrzeitUnlesbar;

    /// <summary>null, solange nur Datum oder Uhrzeit angegeben ist. Beides leer heißt unbefristet.</summary>
    public BenutzerkontoEingabe? Eingabe() =>
        HatUnlesbares ? null
        : !HatFrist() ? new(Name, IstAppAdministrator: IstAppAdministrator)
        : Frist() is { } frist ? new(Name, frist, IstAppAdministrator)
        : null;

    private DateTime? Frist()
    {
        if (FristDatum is not { } datum || FristUhrzeit is not { } uhrzeit) return null;

        var tag = DateOnly.FromDateTime(datum.Date);
        // Unverändert angezeigt heißt unverändert gespeichert: Sonst gälte ein Umbenennen als neue Frist
        if (_geladeneFrist is { } geladen && (tag, FristUhrzeit) == _geladeneAnzeige) return geladen;

        var ortszeit = tag.ToDateTime(TimeOnly.FromTimeSpan(uhrzeit));
        return zeit.LocalTimeZone.IsInvalidTime(ortszeit)
            ? null
            : TimeZoneInfo.ConvertTimeToUtc(ortszeit, zeit.LocalTimeZone);
    }

    private void Pruefen()
    {
        if (!Aktiv)
        {
            Fehler = [];
            return;
        }

        if (Eingabe() is not { } eingabe)
        {
            Fehler = [new("Frist: Datum (TT.MM.JJJJ) und Uhrzeit (hh:mm) angeben oder beide leer lassen.", nameof(BenutzerkontoEingabe.GueltigBis))];
            return;
        }

        // Wie im Dienst: Nur eine neue Frist muss in der Zukunft liegen, umbenennen geht auch nach Ablauf
        DateTime? jetzt = eingabe.GueltigBis == _geladeneFrist ? null : zeit.GetUtcNow().UtcDateTime;
        Fehler = [.. validator.Validieren(eingabe, jetzt).Meldungen];
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_fuelltGerade > 0 || !_felder.Contains(e.PropertyName!)) return;
        IsDirty = true;
        Pruefen();
    }
}
