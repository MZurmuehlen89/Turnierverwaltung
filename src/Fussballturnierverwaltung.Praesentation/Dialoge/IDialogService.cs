using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Praesentation.Dialoge;

public enum UngespeichertAntwort
{
    Speichern,
    Verwerfen,
    Abbrechen,
}

/// <summary>
/// Ersatz für WPFs <c>MessageBox.Show</c> — WinUI 3 kennt keine synchrone MessageBox mehr,
/// nur den asynchronen <c>ContentDialog</c>, der einen
/// <c>XamlRoot</c> benötigt. Der NavigationService kennt kein Fenster, daher hält
/// dieser Singleton den zuletzt aktiven XamlRoot (vom MainWindow beim Start gesetzt).
/// </summary>
public interface IDialogService
{
    /// <param name="bereich">Wo die Änderungen liegen, z. B. „im Reiter ‚Runden‘“ – nötig, wenn der Nutzer sie gerade
    /// nicht sieht (#820).</param>
    Task<UngespeichertAntwort> UngespeicherteAenderungenAbfragenAsync(string? bereich = null);

    /// <summary>Text der Rückfrage, für alle Oberflächen gleich.</summary>
    static string UngespeichertText(string? bereich) =>
        $"Es gibt ungespeicherte Änderungen{(bereich is null ? "" : $" {bereich}")}. Speichern, Verwerfen oder Abbrechen?";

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
