using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Wo der Hell-/Dunkel-Modus liegt (#794): WinUI in <c>einstellungen.json</c>
/// (<see cref="EinstellungenThemeSpeicher"/>), das Web je Browser, damit ein Umschalten nicht alle Sitzungen trifft.</summary>
public interface IThemeSpeicher
{
    ThemeModus Laden();

    void Speichern(ThemeModus modus);
}
