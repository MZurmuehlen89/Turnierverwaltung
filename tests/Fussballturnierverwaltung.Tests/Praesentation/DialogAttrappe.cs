using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>Dialogdienst der ViewModel-Tests (#782): antwortet mit festen Werten und schreibt mit, was gefragt wurde.
/// Dialoge, die ein Test nicht erwartet, liefern „abgebrochen“ statt zu werfen — ein ViewModel, das sie öffnet,
/// fällt dann an der Assertion auf, nicht an einer Ausnahme.</summary>
internal sealed class DialogAttrappe : IDialogService
{
    /// <summary>Antwort auf die Rückfrage vor dem Wegnavigieren.</summary>
    public UngespeichertAntwort UngespeichertAntwort { get; set; } = UngespeichertAntwort.Abbrechen;

    /// <summary>Antwort auf jede Ja/Nein-Rückfrage (Löschen, Neu vorbelegen).</summary>
    public bool BestaetigenAntwort { get; set; }

    public int Rueckfragen { get; private set; }

    /// <summary>Gesetzt bleibt die Rückfrage offen, bis der Test sie beantwortet.</summary>
    public TaskCompletionSource<UngespeichertAntwort>? OffeneRueckfrage { get; set; }

    /// <summary>Wo die Änderungen der letzten Rückfrage laut Aufrufer liegen.</summary>
    public string? LetzterBereich { get; private set; }

    public List<(string Titel, string Nachricht)> Bestaetigungen { get; } = [];

    public Task<UngespeichertAntwort> UngespeicherteAenderungenAbfragenAsync(string? bereich = null)
    {
        Rueckfragen++;
        LetzterBereich = bereich;
        return OffeneRueckfrage?.Task ?? Task.FromResult(UngespeichertAntwort);
    }

    public Task<bool> BestaetigenAsync(string titel, string nachricht)
    {
        Bestaetigungen.Add((titel, nachricht));
        return Task.FromResult(BestaetigenAntwort);
    }

    public Task<byte[]?> BilddateiWaehlenAsync() => Task.FromResult<byte[]?>(null);

    public Task<DateiQuelle?> CsvDateiOeffnenAsync() => Task.FromResult<DateiQuelle?>(null);

    public Task<DateiZiel?> DateiSpeichernUnterAsync(string vorschlagsname, string erweiterungOhnePunkt, string dateiTypAnzeige)
        => Task.FromResult<DateiZiel?>(null);

    public Task AusVorlageErstellenAnzeigenAsync(AusVorlageErstellenViewModel viewModel) => Task.CompletedTask;

    public int TurnierAuswahlen { get; private set; }

    public Task TurnierAuswahlAnzeigenAsync(TurnierTabKoordinator tabKoordinator)
    {
        TurnierAuswahlen++;
        return Task.CompletedTask;
    }
}
