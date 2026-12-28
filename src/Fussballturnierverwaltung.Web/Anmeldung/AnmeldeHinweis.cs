using System.Globalization;
using Fussballturnierverwaltung.Application.Zugaenge;

namespace Fussballturnierverwaltung.Web.Anmeldung;

/// <summary>Meldungen der Anmeldeseite (#658). In der Adresse steht nur ein bekannter Code und eine Zahl (Ende der Frist),
/// nie ein Text: Sonst ließe sich der Seite über einen Link ein beliebiger Satz unterschieben.</summary>
public static class AnmeldeHinweis
{
    public const string ABGEMELDET = "abgemeldet";
    public const string LINK = "link";
    public const string WARTEN = "warten";

    public const string PARAMETER = "grund";
    public const string PARAMETER_ENDE = "bis";

    /// <summary>1.1.2100: was darüber hinausgeht, stammt nicht von hier.</summary>
    private const long HOECHSTES_ENDE = 4_102_444_800;

    private static readonly Dictionary<string, string> _texte = new(StringComparer.OrdinalIgnoreCase)
    {
        [ABGEMELDET] = "Du bist abgemeldet.",
        [LINK] = "Dieser Link gilt nur einmal und nur kurz. Bitte öffne den Browser noch einmal aus dem Programm heraus.",
        [WARTEN] = $"Zu viele falsche PINs. Bitte warte {Fehlversuchssperre.ZEITRAUM.TotalMinutes:0} Minuten oder scanne den QR-Code.",
    };

    public static string Adresse(string? grund) =>
        grund is null ? AnmeldeEndpunkte.ANMELDEN : $"{AnmeldeEndpunkte.ANMELDEN}?{PARAMETER}={grund.ToLowerInvariant()}";

    public static string Adresse(ZugangsFehler? fehler, DateTime? abgelaufenUtc = null)
    {
        var adresse = Adresse(fehler?.ToString());
        if (abgelaufenUtc is not { } ende) return adresse;
        var sekunden = new DateTimeOffset(DateTime.SpecifyKind(ende, DateTimeKind.Utc)).ToUnixTimeSeconds();
        return string.Create(CultureInfo.InvariantCulture, $"{adresse}&{PARAMETER_ENDE}={sekunden}");
    }

    /// <param name="ende">Wert von <see cref="PARAMETER_ENDE"/>; Unlesbares zählt nicht.</param>
    public static string? Text(string? grund, string? ende = null, TimeZoneInfo? zone = null) =>
        grund is null ? null
        : Ortszeit(ende, zone) is { } abgelaufen && grund.Equals(nameof(ZugangsFehler.Abgelaufen), StringComparison.OrdinalIgnoreCase)
            ? ZugangsFehler.Abgelaufen.Meldung(abgelaufen)
        : _texte.TryGetValue(grund, out var text) ? text
        : Enum.GetValues<ZugangsFehler>().Where(f => f.ToString().Equals(grund, StringComparison.OrdinalIgnoreCase))
            .Select(f => f.Meldung()).FirstOrDefault();

    private static DateTime? Ortszeit(string? ende, TimeZoneInfo? zone) =>
        long.TryParse(ende, NumberStyles.None, CultureInfo.InvariantCulture, out var sekunden) && sekunden < HOECHSTES_ENDE
            ? TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(sekunden), zone ?? TimeZoneInfo.Local).DateTime
            : null;
}
