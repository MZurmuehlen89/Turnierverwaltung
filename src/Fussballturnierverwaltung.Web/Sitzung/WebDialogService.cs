using Fussballturnierverwaltung.Praesentation.Dialoge;
using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Dialoge der Web-Oberfläche, einer je Sitzung (#794). Rückfrage und Bestätigung folgen mit dem Layout
/// (Schritt 3); Dateiauswahl, „Aus Vorlage“ und Turnierauswahl mit ihren Bereichen (#797, #799, #807) – bis dahin
/// bietet das Menü die Seiten, die sie brauchen, nicht an.</summary>
public sealed class WebDialogService : IDialogService
{
    public Task<UngespeichertAntwort> UngespeicherteAenderungenAbfragenAsync() => throw new NotSupportedException("#794 Schritt 3");

    public Task<bool> BestaetigenAsync(string titel, string nachricht) => throw new NotSupportedException("#794 Schritt 3");

    public Task<byte[]?> BilddateiWaehlenAsync() => throw new NotSupportedException("#797");

    public Task<string?> CsvDateiOeffnenAsync() => throw new NotSupportedException("#807");

    public Task<string?> DateiSpeichernUnterAsync(string vorschlagsname, string erweiterungOhnePunkt, string dateiTypAnzeige)
        => throw new NotSupportedException("#807");

    public Task AusVorlageErstellenAnzeigenAsync(AusVorlageErstellenViewModel viewModel) => throw new NotSupportedException("#799");

    public Task TurnierAuswahlAnzeigenAsync(TurnierTabKoordinator tabKoordinator) => throw new NotSupportedException("#799");
}
