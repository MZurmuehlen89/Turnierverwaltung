using System.Globalization;
using System.Text;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Display;

namespace Fussballturnierverwaltung.Praesentation.Helpers;

/// <summary>Zeilenformat der Logdatei (#865): Die Meldung steht immer in genau einer Zeile, auch wenn ein Wert darin (etwa
/// ein Name) Zeilenumbrüche oder andere Steuerzeichen enthält. Die Zeilen einer Ausnahme sind eingerückt, damit keine wie
/// ein neuer Eintrag aussieht.</summary>
internal sealed class ProtokollFormat : ITextFormatter
{
    private const string EINRUECKUNG = "    ";

    private readonly MessageTemplateTextFormatter _meldung =
        new("{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}");

    public void Format(LogEvent logEvent, TextWriter output)
    {
        using var meldung = new StringWriter();
        _meldung.Format(logEvent, meldung);
        output.WriteLine(Entschaerfen(meldung.ToString()));

        if (logEvent.Exception is not { } ausnahme)
            return;
        foreach (var zeile in ausnahme.ToString().ReplaceLineEndings("\n").Split('\n'))
            output.WriteLine(EINRUECKUNG + Entschaerfen(zeile));
    }

    /// <summary>Ersetzt Steuerzeichen durch ihre sichtbare Schreibweise; Tabulatoren brechen keine Zeile und bleiben.</summary>
    private static string Entschaerfen(string text)
    {
        if (!text.Any(IstSteuerzeichen))
            return text;

        var ergebnis = new StringBuilder(text.Length);
        foreach (var zeichen in text)
        {
            if (!IstSteuerzeichen(zeichen)) ergebnis.Append(zeichen);
            else if (zeichen == '\n') ergebnis.Append(@"\n");
            else if (zeichen == '\r') ergebnis.Append(@"\r");
            else ergebnis.Append(CultureInfo.InvariantCulture, $@"\u{(int)zeichen:X4}");
        }
        return ergebnis.ToString();
    }

    // U+2028 und U+2029 zählen nicht zu den Steuerzeichen, brechen in Editoren aber die Zeile.
    private static bool IstSteuerzeichen(char zeichen)
        => zeichen is not '\t' && (char.IsControl(zeichen) || zeichen is '\u2028' or '\u2029');
}
