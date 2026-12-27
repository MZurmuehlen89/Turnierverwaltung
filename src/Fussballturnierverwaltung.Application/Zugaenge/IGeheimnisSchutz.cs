namespace Fussballturnierverwaltung.Application.Zugaenge;

/// <summary>Verschlüsselt PIN, QR-Schlüssel und Einmal-Link (#658). WinUI und Web-Server lesen gegenseitig, was der andere
/// geschützt hat; der Schlüssel dazu liegt im Datenordner, nicht in der Datenbank.</summary>
public interface IGeheimnisSchutz
{
    /// <param name="zweck">Trennt die Verwendungen: Was für einen Zweck geschützt ist, öffnet kein anderer.</param>
    string Schuetzen(string zweck, string klartext);

    /// <summary>null, wenn der Text verfälscht ist, einen anderen Zweck hat oder der Schlüssel fehlt (z. B. nach dem
    /// Zurückspielen einer Sicherung auf einem anderen Rechner).</summary>
    string? Oeffnen(string zweck, string geschuetzt);
}
