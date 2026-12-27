using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Application.Abstraktionen;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Application.Zugaenge;
using System.ComponentModel;
using System.Globalization;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Formular eines Benutzers (#847): Name, App-Administrator und die freiwillige Frist in Ortszeit, gespeichert wird
/// UTC.</summary>
public partial class BenutzerFormularViewModel(BenutzerkontoValidator validator, TimeProvider zeit) : ObservableObject
{
    private const string ZEIT_FORMAT = "HH:mm";

    private static readonly HashSet<string> _felder =
        [nameof(Name), nameof(FristDatum), nameof(FristZeit), nameof(IstAppAdministrator)];

    private int _fuelltGerade;
    private DateTime? _geladeneFrist;
    private (DateOnly Tag, string Zeit) _geladeneAnzeige;

    [ObservableProperty] private bool _aktiv;
    [ObservableProperty] private bool _istNeu;
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private string _name = "";
    [ObservableProperty] private bool _istAppAdministrator;
    [ObservableProperty] private DateTimeOffset? _fristDatum;
    [ObservableProperty] private string _fristZeit = "";

    /// <summary>Live-Prüfung mit demselben Validator wie beim Speichern (#602).</summary>
    [ObservableProperty] private IReadOnlyList<Feldfehler> _fehler = [];

    public bool KannSpeichern => Aktiv && IsDirty && Fehler.Count == 0;

    public void Leeren()
    {
        Fuellen(() =>
        {
            Aktiv = IstNeu = IstAppAdministrator = false;
            Name = FristZeit = "";
            FristDatum = null;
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
            FristZeit = ortszeit?.ToString(ZEIT_FORMAT, CultureInfo.InvariantCulture) ?? "";
            _geladeneFrist = eingabe.GueltigBis;
            _geladeneAnzeige = (ortszeit is { } geladen ? DateOnly.FromDateTime(geladen) : default, FristZeit);
        });
        IsDirty = neu;
    }

    private void Fuellen(Action aktion)
    {
        _fuelltGerade++;
        try
        {
            aktion();
        }
        finally
        {
            _fuelltGerade--;
        }
        Pruefen();
    }

    public DateTime Ortszeit(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, zeit.LocalTimeZone);

    /// <summary>null, solange nur Datum oder Uhrzeit angegeben oder eines unlesbar ist. Beides leer heißt unbefristet.</summary>
    public BenutzerkontoEingabe? Eingabe() =>
        FristDatum is null && string.IsNullOrWhiteSpace(FristZeit) ? new(Name, IstAppAdministrator: IstAppAdministrator)
        : Frist() is { } frist ? new(Name, frist, IstAppAdministrator)
        : null;

    private DateTime? Frist()
    {
        if (FristDatum is not { } datum
            || !TimeOnly.TryParseExact(FristZeit.Trim(), ["H:mm", ZEIT_FORMAT], CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var uhrzeit))
            return null;

        var tag = DateOnly.FromDateTime(datum.Date);
        // Unverändert angezeigt heißt unverändert gespeichert: Sonst gälte ein Umbenennen als neue Frist
        if (_geladeneFrist is { } geladen && (tag, FristZeit.Trim()) == _geladeneAnzeige) return geladen;

        var ortszeit = tag.ToDateTime(uhrzeit);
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
            Fehler = [new("Frist: Datum und Uhrzeit (hh:mm) angeben oder beide leer lassen.", nameof(BenutzerkontoEingabe.GueltigBis))];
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
