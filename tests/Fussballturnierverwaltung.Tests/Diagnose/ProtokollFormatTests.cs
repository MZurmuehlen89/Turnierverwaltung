using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Serilog.Events;
using Serilog.Parsing;

namespace Fussballturnierverwaltung.Tests.Diagnose;

/// <summary>#865 K1: Ein Protokolleintrag bleibt ein Eintrag, auch bei Steuerzeichen in einem Wert.</summary>
public class ProtokollFormatTests
{
    private static string[] Zeilen(string vorlage, string wert, Exception? ausnahme = null)
    {
        var eintrag = new LogEvent(
            new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero), LogEventLevel.Information, ausnahme,
            new MessageTemplateParser().Parse(vorlage), [new LogEventProperty("Name", new ScalarValue(wert))]);
        using var ziel = new StringWriter { NewLine = "\n" };
        new ProtokollFormat().Format(eintrag, ziel);
        return ziel.ToString().TrimEnd('\n').Split('\n');
    }

    [Theory]
    [InlineData("A\r\nB", @"A\r\nB")]
    [InlineData("A\nB", @"A\nB")]
    [InlineData("A\u001bB", @"A\u001BB")]
    [InlineData("A\u2028B", @"A\u2028B")]
    public void SteuerzeichenImWert_BleibenInEinerZeileSichtbar(string name, string erwartet) =>
        Zeilen("Rangliste '{Name}' angelegt.", name)
            .Should().Equal($"2026-12-29 12:00:00.000 [INF] Rangliste '{erwartet}' angelegt.");

    [Fact]
    public void Ausnahme_JedeZeileIstEingerueckt()
    {
        var zeilen = Zeilen("Fehler bei {Name}.", "X", new InvalidOperationException("'A\n2026-12-29 [INF] B' fehlt"));

        zeilen.Should().HaveCount(3);
        zeilen.Skip(1).Should().OnlyContain(z => z.StartsWith("    ", StringComparison.Ordinal));
    }
}
