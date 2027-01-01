using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.JSInterop;
using MudBlazor;
using IDialogService = Fussballturnierverwaltung.Praesentation.Dialoge.IDialogService;
using IMudDialogService = MudBlazor.IDialogService;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Dialoge der Web-Oberfläche, einer je Sitzung (#794): Rückfrage und Bestätigung als MudDialog
/// (<see cref="RueckfrageDialog"/>), mit denselben Texten wie der <c>DialogService</c> der WinUI. Dateien kommen per
/// <see cref="DateiAuswahlDialog"/> vom Browser und gehen als Download zurück (#807).
/// <para>Endet die Sitzung mit offenem Dialog (<see cref="SitzungsAblauf.Beendet"/>), gilt er als abgebrochen: Er
/// verschwindet mit dem Browser-Tab, sein Ergebnis käme nie, und der wartende Befehl bliebe für immer offen.</para>
/// <para>Bewusst nicht <c>IDisposable</c>, siehe <see cref="SitzungsDienste"/>.</para></summary>
public sealed class WebDialogService(
    IMudDialogService mudDialoge, SitzungsAblauf sitzung, IJSRuntime js, DateiUebertragung uebertragung) : IDialogService
{
    public async Task<UngespeichertAntwort> UngespeicherteAenderungenAbfragenAsync(string? bereich = null) =>
        await FragenAsync("Ungespeicherte Änderungen", IDialogService.UngespeichertText(bereich),
                new DialogKnopf("Speichern", DialogKnopfRolle.Primaer),
                new DialogKnopf("Verwerfen", DialogKnopfRolle.Sekundaer)) switch
        {
            DialogKnopfRolle.Primaer => UngespeichertAntwort.Speichern,
            DialogKnopfRolle.Sekundaer => UngespeichertAntwort.Verwerfen,
            _ => UngespeichertAntwort.Abbrechen,
        };

    public async Task<bool> BestaetigenAsync(string titel, string nachricht, string bestaetigen = "Ja") =>
        await FragenAsync(titel, nachricht, new DialogKnopf(bestaetigen, DialogKnopfRolle.Primaer))
            == DialogKnopfRolle.Primaer;

    /// <summary>Zeigt die Rückfrage und liefert die Rolle des gewählten Knopfs; „Abbrechen“, Escape und das Ende der
    /// Sitzung liefern <see cref="DialogKnopfRolle.Schliessen"/>.</summary>
    private async Task<DialogKnopfRolle> FragenAsync(string titel, string text, params DialogKnopf[] knoepfe)
    {
        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { d => d.Text, text },
            { d => d.Knoepfe, knoepfe },
        };
        var optionen = new DialogOptions { BackdropClick = false, CloseOnEscapeKey = true, MaxWidth = MaxWidth.ExtraSmall, FullWidth = true };
        return await ZeigenAsync<RueckfrageDialog>(titel, parameter, optionen) is { Canceled: false, Data: DialogKnopfRolle rolle }
            ? rolle : DialogKnopfRolle.Schliessen;
    }

    /// <summary>Die Bytes der gewählten Datei; „Abbrechen“, Escape und das Ende der Sitzung liefern <c>null</c>. Die
    /// Größe prüft der Validator des Formulars wie in WinUI (#797).</summary>
    public Task<byte[]?> BilddateiWaehlenAsync() =>
        DateiWaehlenAsync("Bild wählen", "BildAuswahl", ".png,.jpg,.jpeg", "Bild wählen (PNG oder JPG)");

    /// <summary>Die Bytes der im <see cref="DateiAuswahlDialog"/> gewählten Datei, oder <c>null</c> bei Abbruch.</summary>
    private async Task<byte[]?> DateiWaehlenAsync(string titel, string kennung, string endungen, string beschriftung)
    {
        var parameter = new DialogParameters<DateiAuswahlDialog>
        {
            { d => d.Kennung, kennung },
            { d => d.Endungen, endungen },
            { d => d.Beschriftung, beschriftung },
        };
        var optionen = new DialogOptions { BackdropClick = false, CloseOnEscapeKey = true, MaxWidth = MaxWidth.ExtraSmall, FullWidth = true };
        return await ZeigenAsync<DateiAuswahlDialog>(titel, parameter, optionen)
            is { Canceled: false, Data: byte[] daten } ? daten : null;
    }

    /// <summary>Zeigt den Dialog und wartet auf sein Ergebnis; endet die Sitzung vorher, gilt er als abgebrochen.</summary>
    private async Task<DialogResult> ZeigenAsync<TDialog>(string titel, DialogParameters<TDialog> parameter, DialogOptions optionen)
        where TDialog : Microsoft.AspNetCore.Components.IComponent
    {
        if (sitzung.Beendet.IsCompleted) return DialogResult.Cancel();

        var dialog = await mudDialoge.ShowAsync<TDialog>(titel, parameter, optionen);
        var beendet = await Task.WhenAny(dialog.Result, sitzung.Beendet);
        return beendet == dialog.Result ? await dialog.Result ?? DialogResult.Cancel() : DialogResult.Cancel();
    }

    public async Task<DateiQuelle?> CsvDateiOeffnenAsync() =>
        await DateiWaehlenAsync("CSV-Datei wählen", "CsvAuswahl", ".csv", "CSV-Datei wählen") is { } daten
            ? new DateiQuelle(() => new MemoryStream(daten, writable: false))
            : null;

    /// <summary>Im Browser gibt es keinen Speicherort zu wählen: Das Ziel steht sofort fest, der Download startet erst,
    /// wenn der Inhalt erzeugt ist (#807).</summary>
    public Task<DateiZiel?> DateiSpeichernUnterAsync(string vorschlagsname, string erweiterungOhnePunkt, string dateiTypAnzeige)
        => Task.FromResult<DateiZiel?>(new DateiZiel(vorschlagsname, inhalt => HerunterladenAsync(vorschlagsname, inhalt)));

    private async Task HerunterladenAsync(string name, Stream inhalt)
    {
        var heruntergeladen = await uebertragung.AusfuehrenAsync(async () =>
        {
            using var referenz = new DotNetStreamReference(inhalt, leaveOpen: true);
            await js.InvokeVoidAsync("turnierverwaltung.dateiHerunterladen", name, referenz);
        });
        // Nicht stumm: Sonst gälte der Export als gelungen
        if (!heruntergeladen) throw new FachlicheException(DateiUebertragung.LAEUFT_SCHON);
    }

    public async Task AusVorlageErstellenAnzeigenAsync(AusVorlageErstellenViewModel viewModel)
    {
        var parameter = new DialogParameters<AusVorlageDialog> { { d => d.ViewModel, viewModel } };
        var optionen = new DialogOptions { BackdropClick = false, CloseOnEscapeKey = true, MaxWidth = MaxWidth.Small, FullWidth = true };
        await ZeigenAsync<AusVorlageDialog>("Aus Vorlage erstellen", parameter, optionen);
        // Endet die Sitzung während des Erstellens, liest der Aufrufer das Ergebnis trotzdem erst, wenn es feststeht
        if (viewModel.ErstellenCommand.ExecutionTask is { } laufend) await laufend;
    }

    public async Task TurnierAuswahlAnzeigenAsync(TurnierTabKoordinator tabKoordinator)
    {
        var parameter = new DialogParameters<TurnierAuswahlDialog> { { d => d.Koordinator, tabKoordinator } };
        var optionen = new DialogOptions { BackdropClick = false, CloseOnEscapeKey = true, MaxWidth = MaxWidth.Small, FullWidth = true };
        await ZeigenAsync<TurnierAuswahlDialog>("Turnier auswählen", parameter, optionen);
    }
}
