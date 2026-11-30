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
    public void TriggerOnce_ErfolgreicheAktion_WirdEinmalAusgefuehrt()
    {
        int aufrufe = 0;

        ElementQueries.TriggerOnce(() => aufrufe++);

        aufrufe.Should().Be(1);
    }
}
