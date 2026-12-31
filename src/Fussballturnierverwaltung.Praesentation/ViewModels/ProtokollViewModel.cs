using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Application.Zugaenge;
using Fussballturnierverwaltung.Domain.Entitaeten;
using Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Die Zeilen „Angelegt von … am …“ und „Geändert von … am …“ eines Datensatzes (#660), Zeiten in Ortszeit.
/// Die Namen lädt die Seite mit ihren Daten; das Zeigen selbst fragt nicht mehr ab, weil die Auswahl eines Eintrags
/// das Formular ohne Warten füllt.</summary>
public partial class ProtokollViewModel(ProtokollService service) : ObservableObject
{
    private const string ZEITFORMAT = "dd.MM.yyyy, HH:mm";

    private IReadOnlyDictionary<int, string> _namen = new Dictionary<int, string>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatAngaben))]
    [NotifyPropertyChangedFor(nameof(Zusammen))]
    [NotifyPropertyChangedFor(nameof(Untereinander))]
    private string _angelegt = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatAngaben))]
    [NotifyPropertyChangedFor(nameof(Zusammen))]
    [NotifyPropertyChangedFor(nameof(Untereinander))]
    private string _geaendert = "";

    /// <summary>false bei Bestand ohne Angabe und ohne gewählten Datensatz: Dann entfällt die Anzeige.</summary>
    public bool HatAngaben => Angelegt.Length > 0 || Geaendert.Length > 0;

    /// <summary>Beides in einer Zeile, für Kopf- und Statuszeilen.</summary>
    public string Zusammen => Verbunden(" · ");

    /// <summary>Beides untereinander, für den Fuß eines Formulars.</summary>
    public string Untereinander => Verbunden("\n");

    private string Verbunden(string trenner) => string.Join(trenner, new[] { Angelegt, Geaendert }.Where(z => z.Length > 0));

    public async Task NamenLadenAsync() => _namen = await service.NamenAbrufenAsync();

    public void Zeigen(ProtokollierteEntitaet? entitaet, string anlegenWort = "Angelegt")
    {
        Angelegt = Zeile(anlegenWort, entitaet?.AngelegtAm, entitaet?.AngelegtVonNummer);
        Geaendert = Zeile("Geändert", entitaet?.GeaendertAm, entitaet?.GeaendertVonNummer);
    }

    // Die Namen werden mit den Daten geladen; eine unbekannte Nummer gehört deshalb zu einem gelöschten Konto.
    /// <summary>Eine Zeile wie „erzeugt von Anna am 31.12.2026, 14:32“; leer ohne Zeitpunkt.</summary>
    public string Zeile(string wort, DateTime? amUtc, int? nummer)
    {
        if (amUtc is not { } am) return "";
        var zeit = DateTime.SpecifyKind(am, DateTimeKind.Utc).ToLocalTime().ToString(ZEITFORMAT);
        var von = nummer is { } n ? $" von {_namen.GetValueOrDefault(n, Anmeldeeintrag.AnonymerName(n))}" : "";
        return $"{wort}{von} am {zeit}";
    }
}
