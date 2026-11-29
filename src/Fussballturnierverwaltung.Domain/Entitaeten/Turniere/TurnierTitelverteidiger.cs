using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Domain.Entitaeten.Turniere;

/// <summary>Titelverteidiger eines Turniers (Issue #577, vorher ein Feld an der Instanz): meist einer, bei der CL
/// bis 2023/24 zwei (CL- und Europa-League-Sieger). Die Reihenfolge der Ids ist die Reihenfolge der Liste; der erste
/// Eintrag erhält die feste Gruppe <see cref="TurnierRunde.TitelverteidigerGruppe"/> (#487).</summary>
public class TurnierTitelverteidiger : BasisEntitaet
{
    public int TurnierInstanzId { get; set; }
    public TurnierInstanz TurnierInstanz { get; set; } = null!;

    public int MannschaftId { get; set; }
    public Mannschaft Mannschaft { get; set; } = null!;
}
