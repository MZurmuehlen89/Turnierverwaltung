namespace Fussballturnierverwaltung.Application.Webzugang;

/// <summary>Ein laufender Web-Server (#52).</summary>
/// <param name="Adresse">Unter dieser Adresse antwortet er.</param>
/// <param name="Ende">Schließt ab, wenn er endet: mit der Ursache, wenn er das von sich aus tat, mit <c>null</c>, wenn
/// die App ihn beendet hat.</param>
public sealed record WebServerLauf(string Adresse, Task<string?> Ende);

/// <summary>Der Web-Server, den die App als eigenen Prozess neben sich laufen lässt (#52, K3). Er endet spätestens mit
/// ihr, auch wenn sie abstürzt.</summary>
public interface IWebServer
{
    /// <param name="netz">Die Freigabe im Netz (#843); <c>null</c>: nur dieser Rechner.</param>
    /// <returns>Den Lauf, sobald die Adresse antwortet.</returns>
    /// <exception cref="WebServerException">Er kann nicht gestartet werden; die Meldung nennt die Ursache.</exception>
    Task<WebServerLauf> StartenAsync(Netzzugang? netz = null, CancellationToken abbruch = default);

    /// <summary>Beendet den Server. Ohne laufenden Server tut das nichts.</summary>
    Task BeendenAsync();
}

public sealed class WebServerException(string meldung) : Exception(meldung);
