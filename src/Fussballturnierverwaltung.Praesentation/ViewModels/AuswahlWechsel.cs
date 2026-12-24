using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Domain;
using Fussballturnierverwaltung.Praesentation.Dialoge;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Auswahlwechsel in einem Stammdaten-Editor mit Rückfrage bei ungespeicherten Änderungen (#812). Merkt sich, welchen
/// Eintrag das Formular bearbeitet (<see cref="Gezeigt"/>) – getrennt von der Listenauswahl, denn die ListView leert diese,
/// sobald Suche, Filter oder Neuladen den Eintrag ausblenden.</summary>
#pragma warning disable S107 // sechs Anschlüsse an den Editor (Komposition statt Basisklasse); ein Parameterobjekt wären dieselben sechs
public sealed class AuswahlWechsel<T>(
    IDialogService dialog,
    Func<bool> ungespeichert,
    IAsyncRelayCommand speichern,
    Action<T?> auswahlSetzen,
    Func<int, T?> suchen,
    Action<T?> formularFuellen)
    where T : BasisEntitaet
#pragma warning restore S107
{
    private int _stumm;
    private bool _klaerungLaeuft;

    /// <summary>Der Eintrag im Formular; <c>null</c> bei leerem Formular und bei „Neu“.</summary>
    public T? Gezeigt { get; private set; }

    /// <summary><see cref="Gezeigt"/> in der aktuellen Liste: Nach dem Neuladen ist die gemerkte Instanz veraltet.</summary>
    public T? Aktuell => Gezeigt is null ? null : suchen(Gezeigt.Id) ?? Gezeigt;

    /// <summary>Ruft das Formular beim Füllen, damit <see cref="Gezeigt"/> nachgeführt wird.</summary>
    public void Merken(T? eintrag) => Gezeigt = eintrag;

    /// <summary>Für Auswahlwechsel durch das Programm (Speichern, Löschen, Neu): Sie füllen nichts und fragen nicht. Der
    /// Aufrufer füllt das Formular danach selbst.</summary>
    public IDisposable Stumm()
    {
        _stumm++;
        return new StummBereich(this);
    }

    /// <summary>Die Liste hat <paramref name="neu"/> gewählt.</summary>
    public void Gewaehlt(T? neu)
    {
        if (_stumm > 0 || _klaerungLaeuft) return;
        // Die Änderungen werden gerade gespeichert: Eine Rückfrage dazu wäre falsch, das Formular folgt dem Speichern
        if (speichern.IsRunning)
        {
            AuswahlZeigen(Aktuell);
            return;
        }
        if (!ungespeichert())
        {
            formularFuellen(neu);
            return;
        }
        if (neu is null || neu.Id == Gezeigt?.Id) return;
        _ = WechselnAsync(neu.Id);
    }

    /// <summary>Dieselbe Rückfrage ohne Ziel, vor „Neu“. <c>false</c> = alles bleibt stehen.</summary>
    public async Task<bool> KlaerenAsync()
    {
        if (_klaerungLaeuft) return false;
        if (!ungespeichert()) return true;
        _klaerungLaeuft = true;
        bool geklaert = false;
        try
        {
            geklaert = await FragenUndErledigenAsync();
        }
        finally
        {
            _klaerungLaeuft = false;
            if (!geklaert) AuswahlZeigen(Aktuell);
        }
        return geklaert;
    }

    private async Task WechselnAsync(int zielId)
    {
        if (!await KlaerenAsync()) return;
        // Nach dem Speichern ist die Liste neu geladen: Das Ziel dort per Id suchen
        var ziel = suchen(zielId);
        AuswahlZeigen(ziel);
        formularFuellen(ziel);
    }

    private async Task<bool> FragenUndErledigenAsync()
    {
        switch (await dialog.UngespeicherteAenderungenAbfragenAsync())
        {
            case UngespeichertAntwort.Verwerfen:
                return true;
            case UngespeichertAntwort.Speichern:
                if (speichern.CanExecute(null)) await speichern.ExecuteAsync(null);
                // Meldungen oder Datenbankfehler: Die Eingaben stehen noch
                return !ungespeichert();
            default:
                return false;
        }
    }

    private void AuswahlZeigen(T? eintrag)
    {
        using var _ = Stumm();
        auswahlSetzen(eintrag);
    }

    private sealed class StummBereich(AuswahlWechsel<T> wechsel) : IDisposable
    {
        public void Dispose() => wechsel._stumm--;
    }
}
