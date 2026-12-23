using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;

/// <summary>Von der Kurve der Mannschaftsseite in den Tabellenverlauf (#806): die Runde des Blocks, ggf. eine weitere
/// hervorzuhebende Mannschaft bzw. der Spieltag, dessen Tabelle gezeigt wird.</summary>
public sealed record VerlaufSprung(MannschaftsVerlaufBlock Block, int? WeitereMannschaft = null, int? Spieltag = null);
