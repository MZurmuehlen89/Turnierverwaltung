using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Praesentation.Helpers;

namespace Fussballturnierverwaltung.WinUi.Helpers;

/// <summary>Die Adresse des eingebauten Web-Servers (#658), solange „Web-Zugang“ eingeschaltet ist.</summary>
internal sealed class WebServerAdresse(WebZugang zugang) : IServerAdresse
{
    public Uri? Adresse => zugang.Adresse is { } adresse ? new Uri(adresse) : null;
}
