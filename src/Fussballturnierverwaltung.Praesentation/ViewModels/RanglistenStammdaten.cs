using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Stammdaten des Ranglisten-Editors: was Eintragsliste und Ligapyramide zur Auswahl anbieten.</summary>
public sealed record RanglistenAuswahlDaten(
    IReadOnlyList<Mannschaft> Mannschaften, IReadOnlyList<Land> Laender, IReadOnlyList<Verband> Verbaende);

/// <summary>Lädt Mannschaften, Verbände und Länder des Ranglisten-Editors (#513). Die Abfragen laufen nacheinander:
/// Alle Dienste teilen sich einen DbContext.</summary>
public sealed class RanglistenStammdaten(
    MannschaftService mannschaftService, VerbandService verbandService, LandService landService)
{
    public async Task<RanglistenAuswahlDaten> LadenAsync()
    {
        var mannschaften = await mannschaftService.AlleAbrufenMitLandAsync();
        var verbaende    = await verbandService.AlleAbrufenAsync();
        var laender      = await landService.AlleAbrufenMitVerbandAsync();
        return new RanglistenAuswahlDaten(mannschaften, laender, verbaende);
    }
}
