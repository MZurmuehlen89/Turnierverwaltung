namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Unter welcher Adresse der Web-Server erreichbar ist (#658), für den QR-Code eines Helfers. WinUI fragt den
/// eingebauten Server, der Browser nimmt seine eigene Adresse.</summary>
public interface IServerAdresse
{
    /// <summary>null, solange kein Server läuft.</summary>
    Uri? Adresse { get; }
}
