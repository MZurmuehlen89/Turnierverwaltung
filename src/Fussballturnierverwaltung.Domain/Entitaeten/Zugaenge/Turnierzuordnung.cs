using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Domain.Entitaeten.Zugaenge;

/// <summary>Ein Benutzer gehört zum Team eines Turniers (#847), mit genau einer Gruppe je Turnier.</summary>
public class Turnierzuordnung : BasisEntitaet
{
    public int BenutzerkontoId { get; set; }
    public Benutzerkonto Benutzerkonto { get; set; } = null!;

    public int TurnierInstanzId { get; set; }
    public TurnierInstanz TurnierInstanz { get; set; } = null!;

    public Benutzergruppe Gruppe { get; set; }
}
