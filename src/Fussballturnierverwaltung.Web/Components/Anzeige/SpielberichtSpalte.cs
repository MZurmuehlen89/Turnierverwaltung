using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Web.Components.Anzeige;

/// <summary>Eine Spalte des <c>Spielbericht</c>s (#805): die Karte eines Spiels (<paramref name="Ansicht"/>) oder sonst der
/// Text, der an der Stelle eines noch ausstehenden steht. <paramref name="Kennung"/> ist die Testkennung wie in WinUI.</summary>
public sealed record SpielberichtSpalte(string Kennung, SpielBeinAnsicht? Ansicht = null, string? Platzhalter = null);
