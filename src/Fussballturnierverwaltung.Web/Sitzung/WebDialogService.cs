using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Ein offener Dialog: Titel, Text, Knöpfe; die Antwort ist der Index des gewählten Knopfs.</summary>
public sealed record OffenerDialog(string Titel, string Text, IReadOnlyList<string> Knoepfe, TaskCompletionSource<int> Antwort);

/// <summary>Spike #789: <see cref="IDialogService"/> je Sitzung. Statt eines <c>ContentDialog</c> stellt der
/// <c>DialogHost</c> im Layout den offenen Dialog dar und meldet die Antwort zurück. Bewusst nicht
/// <c>IDisposable</c>: Er wird über eine Fabrik in jeden Seiten-Scope gereicht, und MS-DI würde ihn beim Freigeben
/// der Seite mit freigeben (Fallstrick, siehe Spike-Kommentar).</summary>
public sealed class WebDialogService : IDialogService
{
    public OffenerDialog? Offen { get; private set; }
    public event Action? Geaendert;

    public async Task<UngespeichertAntwort> UngespeicherteAenderungenAbfragenAsync()
    {
        var wahl = await ZeigenAsync("Ungespeicherte Änderungen",
            "Es gibt ungespeicherte Änderungen. Speichern?", ["Speichern", "Verwerfen", "Abbrechen"]);
        return wahl switch { 0 => UngespeichertAntwort.Speichern, 1 => UngespeichertAntwort.Verwerfen, _ => UngespeichertAntwort.Abbrechen };
    }

    public async Task<bool> BestaetigenAsync(string titel, string nachricht) =>
        await ZeigenAsync(titel, nachricht, ["Ja", "Nein"]) == 0;

    /// <summary>Endet eine Sitzung mit offenem Dialog, bliebe der wartende Befehl sonst für immer hängen.</summary>
    public void Abbrechen() => Offen?.Antwort.TrySetResult(-1);

    public void Antworten(int knopf)
    {
        var dialog = Offen;
        Offen = null;
        Geaendert?.Invoke();
        dialog?.Antwort.TrySetResult(knopf);
    }

    private Task<int> ZeigenAsync(string titel, string text, IReadOnlyList<string> knoepfe)
    {
        // Wie WinUI (#406): nur ein Dialog zugleich
        if (Offen is not null) throw new InvalidOperationException("Es ist bereits ein Dialog offen.");
        Offen = new OffenerDialog(titel, text, knoepfe, new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously));
        Geaendert?.Invoke();
        return Offen.Antwort.Task;
    }

    // ── Im Spike nicht umgesetzt (Upload/Download und Dialoge mit eigenem ViewModel kommen später) ──
    public Task<byte[]?> BilddateiWaehlenAsync() => throw new NotSupportedException("Spike #789");
    public Task<string?> CsvDateiOeffnenAsync() => throw new NotSupportedException("Spike #789");
    public Task<string?> DateiSpeichernUnterAsync(string vorschlagsname, string erweiterungOhnePunkt, string dateiTypAnzeige) =>
        throw new NotSupportedException("Spike #789");
    public Task AusVorlageErstellenAnzeigenAsync(AusVorlageErstellenViewModel viewModel) => throw new NotSupportedException("Spike #789");
    public Task TurnierAuswahlAnzeigenAsync(TurnierTabKoordinator tabKoordinator) => throw new NotSupportedException("Spike #789");
}
