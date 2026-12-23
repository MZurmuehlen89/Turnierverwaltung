using System.Text;

namespace Fussballturnierverwaltung.Tests.ImportExport;

/// <summary>Dateiinhalte der Import-/Export-Tests im Speicher (#807).</summary>
internal static class Datenstrom
{
    /// <summary>Ersetzt den Inhalt durch den Text als UTF-8 ohne BOM.</summary>
    internal static void Schreiben(MemoryStream strom, string text)
    {
        strom.SetLength(0);
        strom.Write(Encoding.UTF8.GetBytes(text));
    }

    /// <summary>Wie <see cref="Schreiben"/>, jede Zeile mit Zeilenende.</summary>
    internal static void Zeilen(MemoryStream strom, params string[] zeilen)
        => Schreiben(strom, string.Concat(zeilen.Select(z => z + Environment.NewLine)));

    /// <summary>Der ganze Inhalt, ohne BOM.</summary>
    internal static string Text(MemoryStream strom)
    {
        using var leser = new StreamReader(new MemoryStream(strom.ToArray()), Encoding.UTF8);
        return leser.ReadToEnd();
    }
}
