using System.Text;

namespace Fussballturnierverwaltung.Application.ImportExport;

/// <summary>Lesen und Schreiben des CSV-Formats (Semikolon, UTF-8) für Import und Export (#510).</summary>
internal static class CsvFormat
{
    private const char Trennzeichen = ';';

    /// <summary>Liest eine ganze CSV-Datei (#771): <c>""</c> in einem Feld ist ein Anführungszeichen, Trennzeichen und
    /// Zeilenumbrüche in Anführungszeichen gehören zum Feld.</summary>
    internal static IReadOnlyList<IDictionary<string, string>> ParseCsv(string text)
    {
        var zeilen = ParseZeilen(text);
        if (zeilen.Count < 2) return [];

        var header = zeilen[0];
        var ergebnis = new List<IDictionary<string, string>>();

        for (int i = 1; i < zeilen.Count; i++)
        {
            var werte = zeilen[i];
            if (werte.All(string.IsNullOrWhiteSpace)) continue;
            var zeile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int j = 0; j < Math.Min(header.Count, werte.Count); j++)
                zeile[header[j].Trim()] = werte[j].Trim();
            ergebnis.Add(zeile);
        }

        return ergebnis;
    }

    private static List<List<string>> ParseZeilen(string text)
    {
        var zeilen = new List<List<string>>();
        var felder = new List<string>();
        var aktuell = new StringBuilder();
        bool inAnfuehrung = false;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (inAnfuehrung)
            {
                if (c != '"') aktuell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { aktuell.Append('"'); i++; }
                else inAnfuehrung = false;
            }
            else if (c == '"') inAnfuehrung = true;
            else if (c == Trennzeichen) { felder.Add(aktuell.ToString()); aktuell.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                felder.Add(aktuell.ToString()); aktuell.Clear();
                zeilen.Add(felder);
                felder = [];
            }
            else aktuell.Append(c);
        }

        if (aktuell.Length > 0 || felder.Count > 0)
        {
            felder.Add(aktuell.ToString());
            zeilen.Add(felder);
        }
        return zeilen;
    }

    internal static string KopfZeile(params string[] felder)
        => string.Join(Trennzeichen, felder);

    internal static string DatenZeile(params string[] felder)
        => string.Join(Trennzeichen, felder.Select(CsvFeld));

    private static string CsvFeld(string wert)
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
