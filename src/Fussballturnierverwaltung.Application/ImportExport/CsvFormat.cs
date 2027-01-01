using Fussballturnierverwaltung.Application.Validierung;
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
            if (werte.Count == 1 && string.IsNullOrWhiteSpace(werte[0])) continue; // leere Zeile
            var zeile = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int j = 0; j < Math.Min(header.Count, werte.Count); j++)
                zeile[header[j].Trim()] = werte[j].Trim();
            ergebnis.Add(zeile);
        }

        return ergebnis;
    }

    private static List<List<string>> ParseZeilen(string text) => new ZeichenLeser(text).AlleZeilen();

    /// <summary>Liest den Text Zeichen für Zeichen in Zeilen aus Feldern (#771).</summary>
    private sealed class ZeichenLeser(string text)
    {
        private readonly List<List<string>> _zeilen = [];
        private List<string> _felder = [];
        private readonly StringBuilder _aktuell = new();
        private bool _inAnfuehrung;
        private int _position;

        internal List<List<string>> AlleZeilen()
        {
            while (_position < text.Length)
            {
                char c = text[_position++];
                if (_inAnfuehrung) ImAnfuehrungsstrichLesen(c);
                else AusserhalbLesen(c);
            }

            if (_inAnfuehrung)
                throw new FachlicheException("Die Datei ist fehlerhaft: ein Anführungszeichen wird nicht geschlossen.");
            if (_aktuell.Length > 0 || _felder.Count > 0)
                ZeileBeenden();
            return _zeilen;
        }

        private void ImAnfuehrungsstrichLesen(char c)
        {
            if (c != '"') _aktuell.Append(c);
            else if (NaechstesIst('"')) { _aktuell.Append('"'); _position++; }
            else _inAnfuehrung = false;
        }

        private void AusserhalbLesen(char c)
        {
            if (c == '"') _inAnfuehrung = true;
            else if (c == Trennzeichen) FeldBeenden();
            else if (c is '\n' or '\r')
            {
                if (c == '\r' && NaechstesIst('\n')) _position++;
                ZeileBeenden();
            }
            else _aktuell.Append(c);
        }

        private bool NaechstesIst(char zeichen) => _position < text.Length && text[_position] == zeichen;

        private void FeldBeenden()
        {
            _felder.Add(_aktuell.ToString());
            _aktuell.Clear();
        }

        private void ZeileBeenden()
        {
            FeldBeenden();
            _zeilen.Add(_felder);
            _felder = [];
        }
    }

    internal static string KopfZeile(params string[] felder)
        => string.Join(Trennzeichen, felder);

    internal static string DatenZeile(params string[] felder)
        => string.Join(Trennzeichen, felder.Select(CsvFeld));

    private static string CsvFeld(string wert)
    {
        if (IstFormel(wert))
            return InAnfuehrung('\t' + wert);
        if (wert.Contains(Trennzeichen) || wert.Contains('"') || wert.Contains('\n') || wert.Contains('\r'))
            return InAnfuehrung(wert);
        return wert;
    }

    /// <summary>Tabellenprogramme rechnen ein Feld mit diesem Anfang aus, statt es anzuzeigen (#865). Mit vorangestelltem
    /// Tabulator bleibt es Text; der Import entfernt ihn wieder, weil er jeden Wert beschneidet.</summary>
    private static bool IstFormel(string wert) => wert is ['=' or '+' or '-' or '@', ..];

    private static string InAnfuehrung(string wert) => $"\"{wert.Replace("\"", "\"\"")}\"";

    /// <summary>Schreibt den Text als UTF-8 mit BOM (daran erkennt Excel die Umlaute); der Strom bleibt offen.</summary>
    internal static async Task SchreibenAsync(Stream ziel, string text, CancellationToken ct)
    {
        await using var schreiber = new StreamWriter(ziel, Encoding.UTF8, leaveOpen: true);
        await schreiber.WriteAsync(text.AsMemory(), ct);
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
