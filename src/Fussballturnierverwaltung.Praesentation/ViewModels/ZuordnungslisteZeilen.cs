using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.Helpers;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Eine Rolle zur Auswahl (#847). <see cref="ToString"/> liefert den Namen: So heißt der Eintrag auch im
/// UIA-Baum.</summary>
public sealed record RollenOption(Benutzergruppe Wert, string Name, string Satz)
{
    public static IReadOnlyList<RollenOption> Alle { get; } =
    [
        new(Benutzergruppe.Zuschauer, "Zuschauer", "Sieht das Turnier, ändert nichts."),
        new(Benutzergruppe.Turnierhelfer, "Turnierhelfer", "Trägt Ergebnisse ein und ändert sie."),
        new(Benutzergruppe.Turnierleitung, "Turnierleitung",
            "Leitet das Turnier: Runden, Auslosung, Spielplan, Ergebnisse und Helfer."),
    ];

    /// <summary>Was eine Turnierleitung vergeben darf (#659).</summary>
    public static IReadOnlyList<RollenOption> OhneTurnierleitung { get; } =
        [.. Alle.Where(o => o.Wert != Benutzergruppe.Turnierleitung)];

    public static RollenOption Von(Benutzergruppe gruppe) => Alle.First(o => o.Wert == gruppe);

    public override string ToString() => Name;
}

/// <summary>Was an einer Zeile erlaubt ist (#659).</summary>
public sealed record ZeilenRechte(IReadOnlyList<RollenOption> Rollen, bool IstAenderbar, bool IstEntfernbar);

/// <summary>Eine Zuordnung in der Liste: ein Turnier beim Benutzer oder ein Benutzer im Turnierteam (#847).</summary>
public sealed class ZuordnungZeile(
    int id, string bezeichnung, RollenOption rolle, ZeilenRechte rechte, Action<ZuordnungZeile> rolleGewaehlt)
    : ObservableObject
{
    private RollenOption _rolle = rolle;

    /// <summary>Id des Gegenstücks: des Turniers oder des Benutzers.</summary>
    public int Id { get; } = id;

    public string Bezeichnung { get; } = bezeichnung;

    /// <summary>Bei deaktivierten Benutzern steht die Rolle fest, ebenso bei einer Turnierleitung, die man nicht vergeben
    /// darf (#659).</summary>
    public bool IstAenderbar { get; } = rechte.IstAenderbar;

    public bool IstEntfernbar { get; } = rechte.IstEntfernbar;

    public IReadOnlyList<RollenOption> Rollen { get; } = rechte.Rollen;

    public RollenOption? Rolle
    {
        get => _rolle;
        set
        {
            // Die ComboBox schreibt beim Laden null zurück (WinUI-Fallstrick): Die Rolle bleibt
            if (value is null)
                OberflaechenTakt.Einreihen(() => OnPropertyChanged());
            else if (SetProperty(ref _rolle, value))
                rolleGewaehlt(this);
        }
    }

    public override string ToString() => Bezeichnung;
}

/// <summary>Ein Benutzer oder Turnier, das sich mit Haken hinzufügen lässt (#847).</summary>
public sealed partial class ZuordnungsKandidat(int id, string bezeichnung) : ObservableObject
{
    [ObservableProperty] private bool _istAngehakt;

    public int Id { get; } = id;

    public string Bezeichnung { get; } = bezeichnung;

    public override string ToString() => Bezeichnung;
}
