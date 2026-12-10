using Fussballturnierverwaltung.Application.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

/// <summary>Neutrales Objekt einer Auswahl und einer Ranglisten-Zeile (#729): eine Mannschaft oder ein Land mit Id,
/// Name, weiteren Suchtexten, Bild (Wappen bzw. Flagge) und Verband für den Verbandsfilter.</summary>
public sealed record AuswahlObjekt(int Id, string Name, IReadOnlyList<string> Suchtexte, byte[]? Bild, int? VerbandId)
{
    public static AuswahlObjekt Aus(Mannschaft m) => new(m.Id, m.Name, [m.Kurzname], MannschaftsIcon.Fuer(m), m.Land?.VerbandId);

    public static AuswahlObjekt Aus(Land l) => new(l.Id, l.Name, [l.Kurzname, l.FifaCode], l.Flagge, l.VerbandId);

    public static IReadOnlyList<AuswahlObjekt> Treffer(IEnumerable<AuswahlObjekt> objekte, string? eingabe) =>
        MannschaftsSuche.Treffer(objekte, eingabe, o => o.Name, o => o.Suchtexte);
}
