using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

public class Land : ProtokollierteEntitaet
{
    public string Name { get; set; } = string.Empty;
    public string Kurzname { get; set; } = string.Empty;
    public string FifaCode { get; set; } = string.Empty;
    public Kontinent Kontinent { get; set; }
    public int VerbandId { get; set; }
    public Verband Verband { get; set; } = null!;

    public byte[]? Flagge { get; set; }

    // Rangliste des Landes (#572), in der Regel seine Ligapyramide. Eine neue Saison stellt den Verweis um.
    public int? RanglisteId { get; set; }
    public Rangliste? Rangliste { get; set; }

    public ICollection<Mannschaft> Mannschaften { get; set; } = new List<Mannschaft>();

    // #778: Der UIA-Name eines (noch nicht angezeigten) Eintrags einer Auswahlliste ist ToString() des gebundenen
    // Objekts; der Anzeigetext darin lässt die GUI-Tests einen Eintrag exakt finden, ohne die Liste zu realisieren.
    public override string ToString() => Name;
}
