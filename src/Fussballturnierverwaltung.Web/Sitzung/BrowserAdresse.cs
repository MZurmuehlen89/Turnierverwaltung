using Fussballturnierverwaltung.Application.Webzugang;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Microsoft.AspNetCore.Components;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Die Adresse für andere Geräte (#658): mit Freigabe im Netz die dortige, auch wenn die Seite am PC über
/// localhost offen ist (#843), sonst die, unter der der Browser den Server gerade erreicht.</summary>
public sealed class BrowserAdresse(NavigationManager navigation, Netzzugang? netz = null) : IServerAdresse
{
    public Uri? Adresse => netz?.Url ?? new(navigation.BaseUri);
}
