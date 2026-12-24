using System.ComponentModel;
using System.Runtime.InteropServices;
using FlaUI.Core.Exceptions;
using FlaUI.Core.Tools;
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

    [Fact]
    public void TriggerOnce_Win32TimeoutBeimAusloesen_WirdNichtWiederholt()
    {
        int aufrufe = 0;

        var aktion = () => Wait.Until(
            () => ElementQueries.AttemptActivation(() =>
            {
                ElementQueries.TriggerOnce(() =>
                {
                    aufrufe++;
                    Com.Call(() => throw new COMException("Timeout expired. (0x800705B4)", unchecked((int)0x800705B4)));
                });
                return true;
            }),
            TimeSpan.FromSeconds(5), "aktiviert");

        aktion.Should().Throw<InvalidOperationException>()
            .WithMessage("*not repeated*").WithInnerException<Win32Exception>();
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
