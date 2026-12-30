using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Praesentation.Helpers;

namespace Fussballturnierverwaltung.WinUi.Helpers;

/// <summary>Die Adresse des eingebauten Web-Servers (#658), solange „Web-Zugang“ eingeschaltet ist; mit Freigabe im
/// Netz die, die andere Geräte erreichen (#843).</summary>
internal sealed class WebServerAdresse(WebZugang zugang) : IServerAdresse
{
    public Uri? Adresse => zugang.Netzadresse ?? (zugang.Adresse is { } adresse ? new Uri(adresse) : null);
}
