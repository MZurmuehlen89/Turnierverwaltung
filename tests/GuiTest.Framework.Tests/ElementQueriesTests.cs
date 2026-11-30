using FlaUI.Core.Exceptions;
using FluentAssertions;

namespace GuiTest.Framework.Tests;

public class ElementQueriesTests
{
    [Fact]
    public void TriggerOnce_ZeitueberschreitungBeimAusloesen_WirdNichtWiederholtUndErklaert()
    {
        int aufrufe = 0;

        var aktion = () => Wait.Until(
            () =>
            {
                ElementQueries.TriggerOnce(() =>
                {
                    aufrufe++;
                    throw new TimeoutException("UIA Timeout");
                });
                return true;
            },
            TimeSpan.FromSeconds(5), "Aktivierung");

        aktion.Should().Throw<InvalidOperationException>()
            .WithMessage("*not repeated*").WithInnerException<TimeoutException>();
        aufrufe.Should().Be(1);
    }

    // ── Neuaufbau der Befehlsleiste (#675) ───────────────────────────────

    [Fact]
    public void AttemptActivation_NichtAnklickbar_SuchtNeuUndAktiviert()
    {
        int versuche = 0;

        Wait.Until(
            () => ElementQueries.AttemptActivation(
                () => ++versuche == 1 ? throw new NoClickablePointException() : true),
            TimeSpan.FromSeconds(5), "aktiviert");

        versuche.Should().Be(2);
    }

    [Fact]
    public void AttemptActivation_DauerhaftNichtAnklickbar_NenntDieAusnahmeBeimTimeout()
    {
        var aktion = () => Wait.Until(
            () => ElementQueries.AttemptActivation(() => throw new NoClickablePointException()),
            TimeSpan.FromMilliseconds(300), "aktiviert");

        aktion.Should().Throw<WaitTimeoutException>()
            .WithInnerException<ElementNotAvailableException>()
            .WithInnerException<NoClickablePointException>();
    }

    [Fact]
    public void AttemptActivation_AndereAusnahmen_EndenSofort()
    {
        var aktion = () => ElementQueries.AttemptActivation(() => throw new InvalidOperationException("App beendet"));

        aktion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void AttemptActivation_ZeitueberschreitungBeimAusloesen_EndetSofortOhneWiederholung()
    {
        int aufrufe = 0;

        var aktion = () => Wait.Until(
            () => ElementQueries.AttemptActivation(() =>
            {
                aufrufe++;
                ElementQueries.TriggerOnce(() => throw new TimeoutException("UIA Timeout"));
                return true;
            }),
            TimeSpan.FromSeconds(5), "aktiviert");

        aktion.Should().Throw<InvalidOperationException>().WithMessage("*not repeated*");
        aufrufe.Should().Be(1);
    }

    [Fact]
    public void TriggerOnce_ErfolgreicheAktion_WirdEinmalAusgefuehrt()
    {
        int aufrufe = 0;

        ElementQueries.TriggerOnce(() => aufrufe++);

        aufrufe.Should().Be(1);
    }
}
