using System.Security.Cryptography;
using System.Text.Json;
using Fussballturnierverwaltung.Infrastructure.Persistenz;

namespace Fussballturnierverwaltung.Infrastructure.Datenbankserver;

/// <summary><c>zugang.json</c> des eigenen Datenbankservers (#52): Port und Kennwort des Administrators, verschlüsselt
/// für den Windows-Benutzer.</summary>
internal sealed record ServerZugang(int? Port = null, string? KennwortVerschluesselt = null)
{
    // Ohne leicht verwechselbare Zeichen und ohne alles, was in SQL oder einer Befehlszeile eine Bedeutung hätte.
    private const string ZEICHEN = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    /// <summary>Kryptografischer Zufall, bewusst nicht die <c>Zufallsquelle</c> der App (die lässt sich säen).</summary>
    public static string NeuesKennwort() => RandomNumberGenerator.GetString(ZEICHEN, 32);

    /// <returns>Den gespeicherten Zugang, oder einen leeren, wenn die Datei fehlt oder unlesbar ist.</returns>
    public static ServerZugang Lesen(string pfad)
    {
        if (!File.Exists(pfad))
            return new ServerZugang();
        try
        {
            return JsonSerializer.Deserialize<ServerZugang>(File.ReadAllText(pfad)) ?? new ServerZugang();
        }
        catch (JsonException)
        {
            return new ServerZugang();
        }
    }

    // Erst daneben schreiben, dann ersetzen: Ein hart beendetes Programm hinterlässt so keine halbe Datei.
    public void Speichern(string pfad)
    {
        var neu = pfad + ".neu";
        File.WriteAllText(neu, JsonSerializer.Serialize(this));
        File.Move(neu, pfad, overwrite: true);
    }

    /// <returns>Das Kennwort, oder <c>null</c>, wenn keins gespeichert oder für diesen Benutzer nicht lesbar ist.</returns>
    public string? Kennwort()
    {
        if (KennwortVerschluesselt is null)
            return null;
        try
        {
            return Kennwortschutz.Entschluesseln(KennwortVerschluesselt);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
