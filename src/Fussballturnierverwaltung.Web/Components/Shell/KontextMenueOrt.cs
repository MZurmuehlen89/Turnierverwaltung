using Fussballturnierverwaltung.Praesentation.ViewModels;

namespace Fussballturnierverwaltung.Web.Components.Shell;

/// <summary>Was ein <c>KontextMenue</c> zeigt und wo: an der Stelle des Mauszeigers oder, ohne Maus, unter dem Element
/// <paramref name="AnkerId"/> (#803).</summary>
public sealed record KontextMenueOrt(IReadOnlyList<MenueEintrag> Eintraege, double X, double Y, string? AnkerId = null);
