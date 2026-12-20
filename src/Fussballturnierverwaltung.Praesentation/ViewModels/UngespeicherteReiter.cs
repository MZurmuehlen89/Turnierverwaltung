using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Praesentation.Dialoge;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Ungespeicherte Änderungen der Seite „Turniere“ über alle Reiter (#820): Turnierkopf und Runden liegen im
/// Speicher, auch wenn ein anderer Reiter offen ist. Vor allem, was sie verwerfen würde, fragt diese Klasse einmal nach und
/// speichert oder verwirft dann beide. Die begonnene Vorbelegung hat ihre eigene Rückfrage, sie lässt sich nicht
/// zwischenspeichern.</summary>
public sealed class UngespeicherteReiter(
    TurnierkopfViewModel kopf, RundenViewModel runden, VorbelegungViewModel vorbelegung, IDialogService dialog,
    Action<ViewModelBase> reiterZeigen)
{
    public bool Vorhanden => kopf.HatUngespeicherteAenderungen || runden.HatUngespeicherteAenderungen;

    /// <summary>Auch eine begonnene Vorbelegung: Wird die Auswahl leer, behalten die Reiter ihr Turnier.</summary>
    public bool TurnierHalten => Vorhanden || vorbelegung.Workspace is { HatUngespeicherteAenderungen: true };

    /// <summary>Gerade wird gefragt, gespeichert oder verworfen: Die Reiter fragen nicht selbst noch einmal nach, und das
    /// Neuladen der Liste wartet auf das Ergebnis.</summary>
    public bool KlaerungLaeuft { get; private set; }

    /// <summary>Das Turnier, das die letzte Klärung im Turnierkopf gespeichert hat: Die Liste ist dann veraltet.</summary>
    public TurnierInstanz? ImKopfGespeichert { get; private set; }

    public void KopfGespeichertMerken(TurnierInstanz? instanz) => ImKopfGespeichert = instanz;

    /// <summary>Vor Turnierwechsel, Statuswechsel, „Aus Vorlage erstellen“ und Verlassen der Seite. <c>false</c> = der Nutzer
    /// will bleiben, das Speichern ist gescheitert, oder es wird schon für einen anderen Anlass geklärt (ein zweiter Klick,
    /// während noch gespeichert wird).</summary>
    public async Task<bool> KlaerenAsync() => !KlaerungLaeuft && await EinmalFragenAsync(mitKopf: true);

    /// <summary>Vor dem Speichern des Turnierkopfs: Die Runden bleiben dabei stehen. Nur ein neues Turnier löst das bisherige
    /// ab – dann gingen dessen Runden verloren.</summary>
    public Task<bool> VorKopfSpeichernKlaerenAsync() =>
        kopf.IstNeuModus ? EinmalFragenAsync(mitKopf: false) : VorbelegungKlaerenAsync();

    /// <summary>Vor dem Speichern der Runden geht nur eine begonnene Vorbelegung verloren.</summary>
    public Task<bool> VorbelegungKlaerenAsync() =>
        KlaerungLaeuft ? Task.FromResult(true) : vorbelegung.VerwerfenBestaetigtAsync();

    private async Task<bool> EinmalFragenAsync(bool mitKopf)
    {
        if (KlaerungLaeuft) return true;
        KlaerungLaeuft = true;
        ImKopfGespeichert = null;
        try
        {
            return await vorbelegung.VerwerfenBestaetigtAsync() && await ReiterKlaerenAsync(mitKopf);
        }
        finally { KlaerungLaeuft = false; }
    }

    private async Task<bool> ReiterKlaerenAsync(bool mitKopf)
    {
        bool kopfOffen = mitKopf && kopf.HatUngespeicherteAenderungen;
        if (!kopfOffen && !runden.HatUngespeicherteAenderungen) return true;

        return await dialog.UngespeicherteAenderungenAbfragenAsync(Bereich(kopfOffen, runden.HatUngespeicherteAenderungen)) switch
        {
            UngespeichertAntwort.Speichern => await AlleSpeichernAsync(kopfOffen),
            UngespeichertAntwort.Verwerfen => await AlleVerwerfenAsync(kopfOffen),
            _ => false,
        };
    }

    private static string Bereich(bool kopfOffen, bool rundenOffen) => (kopfOffen, rundenOffen) switch
    {
        (true, true) => "in den Reitern „Turnierkopf“ und „Runden“",
        (true, false) => "im Reiter „Turnierkopf“",
        _ => "im Reiter „Runden“",
    };

    // Der Kopf zuerst: Eine K.-o.-Runde kann sein neues Standard-Regelwerk brauchen (#624).
    private async Task<bool> AlleSpeichernAsync(bool kopfOffen)
    {
        if (kopfOffen)
        {
            if (!await SpeichernAsync(kopf, kopf.SpeichernCommand, () => kopf.HatUngespeicherteAenderungen)) return false;
            if (runden.HatUngespeicherteAenderungen && kopf.AktuelleInstanz is { } instanz && instanz.Id == runden.AktuelleInstanz?.Id)
                runden.KopfstandUebernehmen(instanz);
        }
        return await SpeichernAsync(runden, runden.SpeichernCommand, () => runden.HatUngespeicherteAenderungen);
    }

    private async Task<bool> AlleVerwerfenAsync(bool kopfOffen)
    {
        if (kopfOffen) await kopf.AbbrechenCommand.ExecuteAsync(null);
        if (runden.HatUngespeicherteAenderungen) await runden.AbbrechenCommand.ExecuteAsync(null);
        return true;
    }

    /// <summary>Scheitert das Speichern (Meldungen, Datenbankfehler), zeigt die Seite den Reiter, an dem es liegt.</summary>
    private async Task<bool> SpeichernAsync(ViewModelBase reiter, IAsyncRelayCommand speichern, Func<bool> nochOffen)
    {
        if (nochOffen() && speichern.CanExecute(null)) await speichern.ExecuteAsync(null);
        if (!nochOffen()) return true;
        reiterZeigen(reiter);
        return false;
    }
}
