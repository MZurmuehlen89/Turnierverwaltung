using CommunityToolkit.Mvvm.ComponentModel;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

public record TurnierStatusOption(string Anzeige, TurnierStatus Wert);

/// <summary>Statusauswahl des Turnierkopfs (#448). Die Wahl ist Teil der Eingabe und gilt erst mit „Speichern“
/// (<see cref="EingabeGeaendert"/>, #859).</summary>
public partial class TurnierStatusViewModel : ObservableObject
{
    // Feste Instanzen: Die ComboBox gleicht SelectedItem per Referenz ab (#347).
    private static readonly IReadOnlyList<TurnierStatusOption> _optionen =
        Enum.GetValues<TurnierStatus>().Select(s => new TurnierStatusOption(TurnierStatusText.StatusAnzeigeName(s), s)).ToList();
    private static readonly IReadOnlyList<TurnierStatusOption> _ohneVorlage =
        [.. _optionen.Where(o => o.Wert != TurnierStatus.Vorlage)];

    private int _reaktionenAusgesetzt;
    private bool _zeigtTurnier;

    /// <summary>Der Nutzer hat den Status gewählt.</summary>
    public event Action? EingabeGeaendert;

    [ObservableProperty] private TurnierStatusOption _auswahl = Option(TurnierStatus.Geplant);

    public IReadOnlyList<TurnierStatusOption> Optionen { get; }

    public TurnierStatus Wert => Auswahl.Wert;

    /// <param name="vorlageAnbieten">Zur Vorlage macht ein Turnier nur, wer Turniere verwaltet (#659).</param>
    public TurnierStatusViewModel(bool vorlageAnbieten = true)
    {
        Optionen = vorlageAnbieten ? _optionen : _ohneVorlage;
    }

    /// <summary>Kein Turnier gezeigt: Eine Wahl bleibt ohne Folgen.</summary>
    public void Leeren()
    {
        _zeigtTurnier = false;
        AuswahlSetzen(TurnierStatus.Geplant);
    }

    /// <summary>Zeigt den Status eines Turniers, auch die Vorgabe eines neuen.</summary>
    public void Zeigen(TurnierStatus status)
    {
        _zeigtTurnier = true;
        AuswahlSetzen(status);
    }

    /// <summary>Solange das Eltern-ViewModel ein Turnier lädt, bleiben Rückschreibungen der ComboBox ohne
    /// Folgen. Jeder Aufruf braucht sein <see cref="ReaktionenFortsetzen"/>.</summary>
    public void ReaktionenAussetzen() => _reaktionenAusgesetzt++;

    public void ReaktionenFortsetzen() => _reaktionenAusgesetzt--;

    partial void OnAuswahlChanged(TurnierStatusOption? oldValue, TurnierStatusOption newValue)
    {
        if (_reaktionenAusgesetzt > 0) return;
        // WinUI kann ComboBox.SelectedItem transient auf null zurückschreiben, obwohl der Typ nicht-nullable ist
        // (siehe AuslosungsfilterViewModel.OnVerbandFilterChanged) — null ist nie eine Nutzerauswahl.
        if (newValue is null)
        {
            if (oldValue is not null) AuswahlSetzen(oldValue.Wert);
            return;
        }
        if (_zeigtTurnier) EingabeGeaendert?.Invoke();
    }

    private void AuswahlSetzen(TurnierStatus status)
    {
        ReaktionenAussetzen();
        try { Auswahl = Option(status); }
        finally { ReaktionenFortsetzen(); }
    }

    private static TurnierStatusOption Option(TurnierStatus status) => _optionen.First(o => o.Wert == status);
}
