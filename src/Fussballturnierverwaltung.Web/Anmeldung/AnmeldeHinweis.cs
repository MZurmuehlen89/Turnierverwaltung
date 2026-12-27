using Fussballturnierverwaltung.Application.Zugaenge;

namespace Fussballturnierverwaltung.Web.Anmeldung;

/// <summary>Meldungen der Anmeldeseite (#658). In der Adresse steht nur ein bekannter Code, nie ein Text: Sonst ließe
/// sich der Seite über einen Link ein beliebiger Satz unterschieben.</summary>
public static class AnmeldeHinweis
{
    public const string ABGEMELDET = "abgemeldet";
    public const string LINK = "link";
    public const string WARTEN = "warten";

    public const string PARAMETER = "grund";

    private static readonly Dictionary<string, string> _texte = new(StringComparer.OrdinalIgnoreCase)
    {
        [ABGEMELDET] = "Du bist abgemeldet.",
        [LINK] = "Dieser Link gilt nur einmal und nur kurz. Bitte öffne den Browser noch einmal aus dem Programm heraus.",
        [WARTEN] = $"Zu viele falsche PINs. Bitte warte {Fehlversuchssperre.ZEITRAUM.TotalMinutes:0} Minuten oder scanne den QR-Code.",
    };

    public static string Adresse(string? grund) =>
        grund is null ? AnmeldeEndpunkte.ANMELDEN : $"{AnmeldeEndpunkte.ANMELDEN}?{PARAMETER}={grund.ToLowerInvariant()}";

    public static string Adresse(ZugangsFehler? fehler) => Adresse(fehler?.ToString());

    public static string? Text(string? grund) =>
        grund is null ? null
        : _texte.TryGetValue(grund, out var text) ? text
        : Enum.GetValues<ZugangsFehler>().Where(f => f.ToString().Equals(grund, StringComparison.OrdinalIgnoreCase))
            .Select(f => f.Meldung()).FirstOrDefault();
}
