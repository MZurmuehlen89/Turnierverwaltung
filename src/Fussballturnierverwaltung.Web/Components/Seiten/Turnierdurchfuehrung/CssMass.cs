using System.Globalization;

namespace Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;

/// <summary>Zahlen für CSS und SVG des Turnierbaums: unabhängig von der Kultur der Sitzung.</summary>
internal static class CssMass
{
    public static string Zahl(double wert) => wert.ToString("0.##", CultureInfo.InvariantCulture);
    public static string Px(double wert) => Zahl(wert) + "px";
}
