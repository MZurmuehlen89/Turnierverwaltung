using FluentAssertions;
using Fussballturnierverwaltung.Application.Validierung;
using Fussballturnierverwaltung.Praesentation.Helpers;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Fussballturnierverwaltung.Tests.Praesentation;

/// <summary>#843 K10: Was nicht auf dem Bildschirm steht, muss im Log stehen.</summary>
public class FehlertextTests : ILogEventSink
{
    private readonly List<LogEvent> _ereignisse = [];

    void ILogEventSink.Emit(LogEvent logEvent) => _ereignisse.Add(logEvent);

    private string Anzeigen(Exception ausnahme)
    {
        using var protokoll = new LoggerConfiguration().WriteTo.Sink(this).CreateLogger();
        return Fehlertext.Fuer(ausnahme, protokoll);
    }

    [Fact]
    public void TechnischerFehler_StehtNurImLog()
    {
        var ausnahme = new InvalidOperationException("technisch");

        Anzeigen(ausnahme).Should().Be(Nutzermeldung.UNERWARTET);

        _ereignisse.Should().ContainSingle().Which.Exception.Should().BeSameAs(ausnahme);
    }

    [Fact]
    public void Regelmeldung_WirdNichtProtokolliert()
    {
        Anzeigen(new FachlicheException("Regel")).Should().Be("Regel");

        _ereignisse.Should().BeEmpty();
    }

    [Fact]
    public void RegelmeldungMitUrsache_ProtokolliertDieUrsache()
    {
        var ausnahme = new FachlicheException("Regel", new InvalidOperationException("Ursache"));

        Anzeigen(ausnahme).Should().Be("Regel");

        _ereignisse.Should().ContainSingle().Which.Exception.Should().BeSameAs(ausnahme);
    }
}
