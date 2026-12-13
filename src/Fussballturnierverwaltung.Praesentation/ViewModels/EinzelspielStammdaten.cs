using Fussballturnierverwaltung.Application.Ranglisten;
using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Application.Turniere;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Auswahl der freien Einzelspiel-Simulation, so wie die Dienste sie liefern; Sortieren und Füllen der
/// Listen bleiben im ViewModel.</summary>
public sealed record EinzelspielAuswahlDaten(
    IReadOnlyList<Mannschaft> Mannschaften, IReadOnlyList<Regelwerk> Regelwerke,
    IReadOnlyList<Verband> Verbaende, Ligazugehoerigkeit Ligazugehoerigkeit);

/// <summary>Lädt, was die Seite beim Öffnen braucht (#513). Die Abfragen laufen nacheinander: Alle Dienste teilen
/// sich einen DbContext.</summary>
public sealed class EinzelspielStammdaten(
    MannschaftService mannschaftService, RegelwerkService regelwerkService,
    VerbandService verbandService, RanglisteService ranglisteService)
{
    public async Task<EinzelspielAuswahlDaten> LadenAsync()
    {
        var mannschaften = await mannschaftService.AlleAbrufenMitLandAsync();
        var regelwerke   = await regelwerkService.AlleAbrufenAsync();
        var verbaende    = await verbandService.AlleAbrufenAsync();
        var ligen        = await ranglisteService.LigazugehoerigkeitAbrufenAsync();
        return new EinzelspielAuswahlDaten(mannschaften, regelwerke, verbaende, ligen);
    }
}
