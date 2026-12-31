using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;

namespace Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

public class Verband : ProtokollierteEntitaet
{
    public string Name { get; set; } = string.Empty;
    public string Kurzname { get; set; } = string.Empty;

    public byte[]? Logo { get; set; }

    // Rangliste des Verbands (#572), etwa die FIFA-Weltrangliste (für alle Verbände dieselbe, gefiltert nach Verband).
    public int? RanglisteId { get; set; }
    public Rangliste? Rangliste { get; set; }

    // Vereinsrangliste des Verbands (#574), etwa der UEFA-Klub-Koeffizient: ordnet die Verbandsquote bei
    // Vereinswettbewerben (Klub-WM), denn die Rangliste oben enthält dort nur Nationalmannschaften.
    public int? VereinsRanglisteId { get; set; }
    public Rangliste? VereinsRangliste { get; set; }

    public ICollection<Land> Laender { get; set; } = new List<Land>();
}
