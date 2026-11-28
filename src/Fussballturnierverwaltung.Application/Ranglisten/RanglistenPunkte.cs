using System.Globalization;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Application.Ranglisten;

/// <summary>Punkte einer Rangliste als Text und zurück (#729). Mannschaften: ganze Zahlen; Länder: bis zu drei
/// Nachkommastellen. Fest in deutscher Schreibweise (Komma, keine Tausenderpunkte), damit „1.234“ nicht als 1234
/// gelesen wird. Leerer oder ungültiger Text ergibt „keine Punkte“ (<c>null</c>).</summary>
public static class RanglistenPunkte
{
    private static readonly CultureInfo _kultur = CultureInfo.GetCultureInfo("de-DE");

    public static string Formatieren(decimal? punkte, RanglistenArt art) => punkte switch
    {
        null => string.Empty,
        { } p when art == RanglistenArt.Laender => p.ToString("0.000", _kultur),
        { } p => decimal.Truncate(p).ToString("0", _kultur)
    };

    public static decimal? Lesen(string? text, RanglistenArt art)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var stil = art == RanglistenArt.Laender
            ? NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint
            : NumberStyles.AllowLeadingSign;
        if (!decimal.TryParse(text.Trim(), stil, _kultur, out var wert))
            return null;

        if (art == RanglistenArt.Laender)
            return decimal.Round(wert, 3) != wert ? null : wert;

        // Mannschaften: ganze Zahlen im int-Bereich, sonst „keine Punkte“ (der Aufrufer castet auf int).
        return wert is >= int.MinValue and <= int.MaxValue ? wert : null;
    }
}
