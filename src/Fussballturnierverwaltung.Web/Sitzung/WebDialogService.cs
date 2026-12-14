using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Shell;
using MudBlazor;
using IDialogService = Fussballturnierverwaltung.Praesentation.Dialoge.IDialogService;
using IMudDialogService = MudBlazor.IDialogService;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Dialoge der Web-Oberfläche, einer je Sitzung (#794): Rückfrage und Bestätigung als MudDialog
/// (<see cref="RueckfrageDialog"/>), mit denselben Texten wie der <c>DialogService</c> der WinUI. Dateiauswahl, „Aus
/// Vorlage“ und Turnierauswahl folgen mit ihren Bereichen (#797, #799, #807) – bis dahin bietet das Menü die Seiten,
/// die sie brauchen, nicht an.
/// <para>Endet die Sitzung mit offenem Dialog (<see cref="SitzungsAblauf.Beendet"/>), gilt er als abgebrochen: Er
/// verschwindet mit dem Browser-Tab, sein Ergebnis käme nie, und der wartende Befehl bliebe für immer offen.</para>
/// <para>Bewusst nicht <c>IDisposable</c>, siehe <see cref="SitzungsDienste"/>.</para></summary>
public sealed class WebDialogService(IMudDialogService mudDialoge, SitzungsAblauf sitzung) : IDialogService
{
    public async Task<UngespeichertAntwort> UngespeicherteAenderungenAbfragenAsync() =>
        await FragenAsync("Ungespeicherte Änderungen", "Es gibt ungespeicherte Änderungen. Speichern, Verwerfen oder Abbrechen?",
                new DialogKnopf("Speichern", DialogKnopfRolle.Primaer),
                new DialogKnopf("Verwerfen", DialogKnopfRolle.Sekundaer)) switch
        {
            DialogKnopfRolle.Primaer => UngespeichertAntwort.Speichern,
            DialogKnopfRolle.Sekundaer => UngespeichertAntwort.Verwerfen,
            _ => UngespeichertAntwort.Abbrechen,
        };

    public async Task<bool> BestaetigenAsync(string titel, string nachricht) =>
        await FragenAsync(titel, nachricht, new DialogKnopf("Ja", DialogKnopfRolle.Primaer)) == DialogKnopfRolle.Primaer;

    /// <summary>Zeigt die Rückfrage und liefert die Rolle des gewählten Knopfs; „Abbrechen“, Escape und das Ende der
    /// Sitzung liefern <see cref="DialogKnopfRolle.Schliessen"/>.</summary>
    private async Task<DialogKnopfRolle> FragenAsync(string titel, string text, params DialogKnopf[] knoepfe)
    {
        if (sitzung.Beendet.IsCompleted) return DialogKnopfRolle.Schliessen;

        var parameter = new DialogParameters<RueckfrageDialog>
        {
            { d => d.Text, text },
            { d => d.Knoepfe, knoepfe },
        };
        var optionen = new DialogOptions { BackdropClick = false, CloseOnEscapeKey = true, MaxWidth = MaxWidth.ExtraSmall, FullWidth = true };
        var dialog = await mudDialoge.ShowAsync<RueckfrageDialog>(titel, parameter, optionen);

        var beendet = await Task.WhenAny(dialog.Result, sitzung.Beendet);
        if (beendet != dialog.Result) return DialogKnopfRolle.Schliessen;
        return await dialog.Result is { Canceled: false, Data: DialogKnopfRolle rolle } ? rolle : DialogKnopfRolle.Schliessen;
    }

    public Task<byte[]?> BilddateiWaehlenAsync() => throw new NotSupportedException("#797");

    public Task<string?> CsvDateiOeffnenAsync() => throw new NotSupportedException("#807");

    public Task<string?> DateiSpeichernUnterAsync(string vorschlagsname, string erweiterungOhnePunkt, string dateiTypAnzeige)
        => throw new NotSupportedException("#807");

    public Task AusVorlageErstellenAnzeigenAsync(AusVorlageErstellenViewModel viewModel) => throw new NotSupportedException("#799");

    public Task TurnierAuswahlAnzeigenAsync(TurnierTabKoordinator tabKoordinator) => throw new NotSupportedException("#799");
}
