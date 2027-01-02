using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;

namespace Fussballturnierverwaltung.Application.Turniere;

/// <summary>Gastteilnehmer (#373): Hat ein Turnier einen Verbandsfilter, ist die Quote eines anderen Verbands eine
/// Gastquote – eine Obergrenze statt einer Mindestzahl, und sie lässt die Mannschaften ihres Verbands zu.</summary>
public static class Gastregel
{
    /// <summary>Die FIFA als Weltebene hat keine Gäste (#211), und mit Landfilter gilt nur das Land.</summary>
    /// <param name="filterVerband">Verbandsfilter des Turniers; <c>null</c> ohne Filter.</param>
    public static bool IstGast(Verband? filterVerband, int? landId, int quotenVerbandId) =>
        landId is null && filterVerband is not null && filterVerband.Kurzname != "FIFA" && filterVerband.Id != quotenVerbandId;
}
