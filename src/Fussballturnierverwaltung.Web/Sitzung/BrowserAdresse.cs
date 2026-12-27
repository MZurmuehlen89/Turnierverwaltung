using Fussballturnierverwaltung.Praesentation.Helpers;
using Microsoft.AspNetCore.Components;

namespace Fussballturnierverwaltung.Web.Sitzung;

/// <summary>Die Adresse, unter der der Browser den Server gerade erreicht (#658).</summary>
public sealed class BrowserAdresse(NavigationManager navigation) : IServerAdresse
{
    public Uri? Adresse => new(navigation.BaseUri);
}
