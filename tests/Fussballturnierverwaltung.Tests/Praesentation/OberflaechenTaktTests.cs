using FluentAssertions;
using Fussballturnierverwaltung.Praesentation.Helpers;

namespace Fussballturnierverwaltung.Tests.Praesentation;

public class OberflaechenTaktTests
{
    [Fact]
    public void Einreihen_RuftDieAktionNieImAufrufSelbstAuf()
    {
        using var kontext = new SammelKontext();
        var gelaufen = 0;

        OberflaechenTakt.Einreihen(() => gelaufen++);

        gelaufen.Should().Be(0, "die Aktion läuft erst nach der laufenden Bindungsoperation (#335, #447)");
        kontext.Wartend.Should().Be(1);
        kontext.AllesAusfuehren();
        gelaufen.Should().Be(1);
    }

    [Fact]
    public void Einreihen_OhneKontext_TutNichtsUndWirftNicht()
    {
        var vorher = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            var gelaufen = false;

            var einreihen = () => OberflaechenTakt.Einreihen(() => gelaufen = true);

            einreihen.Should().NotThrow();
            gelaufen.Should().BeFalse();
        }
        finally { SynchronizationContext.SetSynchronizationContext(vorher); }
    }

    [Fact]
    public void Einreihen_ImLeerlauf_GehtOhneHinterlegteUmsetzungTrotzdemAnDenKontext()
    {
        using var kontext = new SammelKontext();
        var gelaufen = false;

        OberflaechenTakt.Einreihen(() => gelaufen = true, imLeerlauf: true);
        kontext.AllesAusfuehren();

        gelaufen.Should().BeTrue();
    }
}
