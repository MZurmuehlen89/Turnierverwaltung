using CommunityToolkit.Mvvm.Input;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Praesentation.Dialoge;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Ungespeicherte Änderungen der Seite „Turniere“ über alle Reiter (#820): Turnierkopf und Runden liegen im
/// Speicher, auch wenn ein anderer Reiter offen ist, ebenso das Turnierteam (#859). Vor allem, was sie verwerfen würde,
/// fragt diese Klasse einmal nach und speichert oder verwirft dann alle offenen. Die begonnene Vorbelegung hat ihre eigene Rückfrage, sie lässt sich nicht
/// zwischenspeichern.</summary>
#pragma warning disable S107 // die vier Reiter, die Rückfrage und der Weg zum Reiter gehören zusammen
public sealed class UngespeicherteReiter(
    TurnierkopfViewModel kopf, RundenViewModel runden, TurnierteamViewModel team, VorbelegungViewModel vorbelegung,
    IDialogService dialog, Action<ViewModelBase> reiterZeigen)
#pragma warning restore S107
{
    public bool Vorhanden => Offene(mitKopf: true).Count > 0;

    /// <summary>Auch eine begonnene Vorbelegung: Wird die Auswahl leer, behalten die Reiter ihr Turnier.</summary>
    public bool TurnierHalten => Vorhanden || vorbelegung.IstBegonnen;

    /// <summary>Gerade wird gefragt, gespeichert oder verworfen: Die Reiter fragen nicht selbst noch einmal nach, und das
    /// Neuladen der Liste wartet auf das Ergebnis.</summary>
    public bool KlaerungLaeuft { get; private set; }

    /// <summary>Das Turnier, das die letzte Klärung im Turnierkopf gespeichert hat: Die Liste ist dann veraltet.</summary>
    public TurnierInstanz? ImKopfGespeichert { get; private set; }

    public void KopfGespeichertMerken(TurnierInstanz? instanz) => ImKopfGespeichert = instanz;

    /// <summary>Vor Turnierwechsel, Speichern eines neuen Status, „Aus Vorlage erstellen“ und Verlassen der Seite. <c>false</c> = der Nutzer
    /// will bleiben, das Speichern ist gescheitert, oder es wird schon für einen anderen Anlass geklärt (ein zweiter Klick,
    /// während noch gespeichert wird).</summary>
    public async Task<bool> KlaerenAsync() => !KlaerungLaeuft && await EinmalFragenAsync(mitKopf: true);

    /// <summary>Vor dem Speichern des Turnierkopfs: Die anderen Reiter bleiben dabei stehen. Ein neues Turnier löst das
    /// bisherige ab, ein neuer Status sperrt die Runden oder nimmt das Turnierteam weg (#859) – dann erst klären.</summary>
    public Task<bool> VorKopfSpeichernKlaerenAsync() =>
        kopf.IstNeuModus || kopf.StatusGeaendert ? EinmalFragenAsync(mitKopf: false) : VorbelegungKlaerenAsync();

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
        var offene = Offene(mitKopf);
        if (offene.Count == 0) return true;

        return await dialog.UngespeicherteAenderungenAbfragenAsync(Bereich(offene)) switch
        {
            UngespeichertAntwort.Speichern => await AlleSpeichernAsync(offene),
            UngespeichertAntwort.Verwerfen => await AlleVerwerfenAsync(offene),
            _ => false,
        };
    }

    // Der Kopf zuerst: Eine K.-o.-Runde kann sein neues Standard-Regelwerk brauchen (#624). Ein neuer Status dagegen sperrt
    // die Runden (#859), dann kommt er zuletzt.
    private List<Reiter> Offene(bool mitKopf)
    {
        var kopfReiter = new Reiter(kopf, "Turnierkopf", () => mitKopf && kopf.HatUngespeicherteAenderungen,
            kopf.SpeichernCommand, kopf.AbbrechenCommand);
        List<Reiter> reiter =
        [
            new(runden, "Runden", () => runden.HatUngespeicherteAenderungen, runden.SpeichernCommand, runden.AbbrechenCommand),
            new(team, "Turnierteam", () => team.HatUngespeicherteAenderungen, team.SpeichernCommand, team.AbbrechenCommand),
        ];
        reiter.Insert(kopf.StatusGeaendert ? reiter.Count : 0, kopfReiter);
        return [.. reiter.Where(r => r.Offen())];
    }

    private static string Bereich(List<Reiter> offene)
    {
        var namen = offene.Select(r => $"„{r.Name}“").ToList();
        return namen.Count == 1
            ? $"im Reiter {namen[0]}"
            : $"in den Reitern {string.Join(", ", namen.SkipLast(1))} und {namen[^1]}";
    }

    private async Task<bool> AlleSpeichernAsync(List<Reiter> offene)
    {
        if (offene.Exists(r => r.Ansicht == runden) && !await KopfVorDenRundenAsync()) return false;
        foreach (var reiter in offene)
        {
            if (!await SpeichernAsync(reiter)) return false;
            if (reiter.Ansicht == kopf) KopfstandWeitergeben();
        }
        return true;
    }

    // Nur bei neuem Status: Sonst kommt der Kopf ohnehin zuerst oder bleibt bewusst offen
    private async Task<bool> KopfVorDenRundenAsync()
    {
        if (!kopf.StatusGeaendert) return true;
        if (!await kopf.OhneStatusSpeichernAsync())
        {
            reiterZeigen(kopf);
            return false;
        }
        KopfstandWeitergeben();
        return true;
    }

    private void KopfstandWeitergeben()
    {
        if (runden.HatUngespeicherteAenderungen && kopf.AktuelleInstanz is { } instanz && instanz.Id == runden.AktuelleInstanz?.Id)
            runden.KopfstandUebernehmen(instanz);
    }

    private static async Task<bool> AlleVerwerfenAsync(List<Reiter> offene)
    {
        foreach (var reiter in offene.Where(r => r.Offen()))
            await reiter.Abbrechen.ExecuteAsync(null);
        return true;
    }

    /// <summary>Scheitert das Speichern (Meldungen, Datenbankfehler), zeigt die Seite den Reiter, an dem es liegt.</summary>
    private async Task<bool> SpeichernAsync(Reiter reiter)
    {
        if (reiter.Offen() && reiter.Speichern.CanExecute(null)) await reiter.Speichern.ExecuteAsync(null);
        if (!reiter.Offen()) return true;
        reiterZeigen(reiter.Ansicht);
        return false;
    }

    private sealed record Reiter(
        ViewModelBase Ansicht, string Name, Func<bool> Offen, IAsyncRelayCommand Speichern, IAsyncRelayCommand Abbrechen);
}
