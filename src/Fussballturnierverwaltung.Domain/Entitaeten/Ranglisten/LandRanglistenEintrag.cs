using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;

/// <summary>Eintrag einer Länder-Rangliste (#729), etwa der UEFA-Länderwertung. Punkte mit drei Nachkommastellen.</summary>
public class LandRanglistenEintrag : BasisEntitaet
{
    public int RanglisteId { get; set; }
    public Rangliste Rangliste { get; set; } = null!;
    public int LandId { get; set; }
    public Land Land { get; set; } = null!;
    public int Rang { get; set; }
    public decimal? Punkte { get; set; }
}
