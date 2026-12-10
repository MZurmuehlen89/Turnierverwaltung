using Fussballturnierverwaltung.WinUi.ViewModels;

namespace Fussballturnierverwaltung.WinUi.Dialoge;

public enum UngespeichertAntwort
{
    Speichern,
    Verwerfen,
    Abbrechen,
}

/// <summary>
/// Ersatz für WPFs <c>MessageBox.Show</c> — WinUI 3 kennt keine synchrone MessageBox mehr,
/// nur den asynchronen <see cref="Microsoft.UI.Xaml.Controls.ContentDialog"/>, der einen
/// <see cref="XamlRoot"/> benötigt. Der NavigationService kennt kein Fenster, daher hält
/// dieser Singleton den zuletzt aktiven XamlRoot (vom MainWindow beim Start gesetzt).
/// </summary>
public interface IDialogService
{
    Task<UngespeichertAntwort> UngespeicherteAenderungenAbfragenAsync();

    Task<bool> BestaetigenAsync(string titel, string nachricht);

    /// <summary>Öffnet den Datei-Auswahldialog für ein Bild (png/jpg) und liefert dessen Rohdaten,
    /// oder null bei Abbruch.</summary>
    Task<byte[]?> BilddateiWaehlenAsync();

    /// <summary>Öffnet den Datei-Auswahldialog für eine CSV-Datei und liefert deren vollen Pfad,
    /// oder null bei Abbruch (#290, Import/Export).</summary>
    Task<string?> CsvDateiOeffnenAsync();

    /// <summary>Öffnet den Speicherort-Dialog für eine Datei mit Vorschlagsnamen und liefert den
    /// vollen Pfad, oder null bei Abbruch (#290, Import/Export). WinUI 3 kennt anders als WPFs
    /// SaveFileDialog kein InitialDirectory für einen beliebigen Pfad — der Nutzer landet im
    /// Standardordner (Dokumente) und muss ggf. selbst navigieren.</summary>
    Task<string?> DateiSpeichernUnterAsync(string vorschlagsname, string erweiterungOhnePunkt, string dateiTypAnzeige);

    /// <summary>Zeigt den „Aus Vorlage erstellen“-Dialog (#297) für das übergebene ViewModel; das Ergebnis steht danach
    /// in <see cref="AusVorlageErstellenViewModel.ErstellteInstanz"/>. Die Rückfrage vor dem Öffnen gehört dem Aufrufer:
    /// es kann nur ein ContentDialog offen sein (#406).</summary>
    Task AusVorlageErstellenAnzeigenAsync(AusVorlageErstellenViewModel viewModel);

    /// <summary>Zeigt die Popup-Turnierauswahl (#300); die Auswahl wirkt sofort im Koordinator, der Dialog schließt nur.</summary>
    Task TurnierAuswahlAnzeigenAsync(TurnierTabKoordinator tabKoordinator);
}
