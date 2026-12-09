using System.Text;

namespace Fussballturnierverwaltung.Application.ImportExport;

/// <summary>Lesen und Schreiben des CSV-Formats (Semikolon, UTF-8) für Import und Export (#510).</summary>
internal static class CsvFormat
{
    private const char Trennzeichen = ';';

    internal static IReadOnlyList<IDictionary<string, string>> ParseCsv(string[] zeilen)
    {
        if (zeilen.Length < 2) return [];

        var header = ParseZeile(zeilen[0]);
        var ergebnis = new List<IDictionary<string, string>>();

        for (int i = 1; i < zeilen.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(zeilen[i])) continue;
            var werte = ParseZeile(zeilen[i]);
            var zeile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int j = 0; j < Math.Min(header.Count, werte.Count); j++)
                zeile[header[j].Trim()] = werte[j].Trim();
            ergebnis.Add(zeile);
        }

        return ergebnis;
    }

    internal static List<string> ParseZeile(string zeile)
    {
        var felder = new List<string>();
        var aktuell = new StringBuilder();
        bool inAnfuehrung = false;

        foreach (char c in zeile)
        {
            if (c == '"') { inAnfuehrung = !inAnfuehrung; continue; }
            if (c == Trennzeichen && !inAnfuehrung) { felder.Add(aktuell.ToString()); aktuell.Clear(); continue; }
            aktuell.Append(c);
        }
        felder.Add(aktuell.ToString());
        return felder;
    }

    internal static string KopfZeile(params string[] felder)
        => string.Join(Trennzeichen, felder);

    internal static string DatenZeile(params string[] felder)
        => string.Join(Trennzeichen, felder.Select(CsvFeld));

    internal static string CsvFeld(string wert)
    {
        if (wert.Contains(Trennzeichen) || wert.Contains('"') || wert.Contains('\n'))
            return $"\"{wert.Replace("\"", "\"\"")}\"";
        return wert;
    }

    internal static void SicherstellenVerzeichnis(string dateipfad)
    {
        var verz = Path.GetDirectoryName(dateipfad);
        if (!string.IsNullOrWhiteSpace(verz))
            Directory.CreateDirectory(verz);
    }

    internal static string Wert(IDictionary<string, string> zeile, string feld, string standard = "")
        => zeile.TryGetValue(feld, out var v) ? v.Trim() : standard;

    internal static int ParseInt(IDictionary<string, string> zeile, string feld, int standard)
        => zeile.TryGetValue(feld, out var s) && int.TryParse(s, out var v) ? v : standard;

    /// <summary>Ein Enum-Wert nach Namen; <c>null</c>, wenn die Spalte fehlt oder der Wert unbekannt ist.</summary>
    internal static T? ParseEnum<T>(IDictionary<string, string> zeile, string feld) where T : struct, Enum
        => zeile.TryGetValue(feld, out var s) && Enum.TryParse<T>(s.Trim(), true, out var v) && Enum.IsDefined(v)
            ? v
            : null;
}
