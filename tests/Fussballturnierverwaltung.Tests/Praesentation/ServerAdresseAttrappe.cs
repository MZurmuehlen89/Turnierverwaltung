using Fussballturnierverwaltung.Praesentation.Helpers;

namespace Fussballturnierverwaltung.Tests.Praesentation;

internal sealed class ServerAdresseAttrappe : IServerAdresse
{
    public Uri? Adresse { get; set; } = new("http://localhost:5080");
}
