namespace Fussballturnierverwaltung.WebTests;

/// <summary>Werte direkt aus der Datenbank des Servers: zeigt, was wirklich gespeichert ist.</summary>
public static class Abfragen
{
    public static Task<long> SpieleAsync(this WebServer server, string turnier) => server.Datenbank.WertLesenAsync<long>(
        """
        SELECT COUNT(*) FROM "Spiele" s
        JOIN "TurnierRunden" r ON r."Id" = s."TurnierRundeId"
        JOIN "TurnierInstanzen" i ON i."Id" = r."TurnierInstanzId"
        WHERE i."Name" = @turnier
        """, ("turnier", turnier));
}
