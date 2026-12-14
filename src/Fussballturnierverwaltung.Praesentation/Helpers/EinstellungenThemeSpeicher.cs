using Fussballturnierverwaltung.Application.Einstellungen;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Der Modus in den Benutzereinstellungen, wie bisher in WinUI (#794).</summary>
public sealed class EinstellungenThemeSpeicher(EinstellungenService einstellungenService) : IThemeSpeicher
{
    public ThemeModus Laden() => einstellungenService.Laden().ThemeModus;

    public void Speichern(ThemeModus modus)
    {
        var einstellungen = einstellungenService.Laden();
        einstellungen.ThemeModus = modus;
        einstellungenService.Speichern(einstellungen);
    }
}
