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

    // ── Sitzung des Ablaufs (#794 K4) ────────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Einreihen_AusFremdemThread_GehtAnDieSitzungDesEigenenAblaufs()
    {
        var sitzungA = new List<Action>();
        var sitzungB = new List<Action>();
        var gelaufen = new List<string>();

        // Je ein Ablauf einer Browser-Sitzung, der Arbeit in einen Thread ohne Synchronisationskontext auslagert
        static async Task AblaufAsync(List<Action> sitzung, Action aktion)
        {
            OberflaechenTakt.SitzungFuerAblaufSetzen(sitzung.Add);
            await Task.Run(() => OberflaechenTakt.Einreihen(aktion));
        }
        await Task.WhenAll(AblaufAsync(sitzungA, () => gelaufen.Add("A")), AblaufAsync(sitzungB, () => gelaufen.Add("B")));

        gelaufen.Should().BeEmpty("die Aktion läuft erst in der Sitzung");
        sitzungA.Should().ContainSingle();
        sitzungB.Should().ContainSingle();
        sitzungA[0]();
        sitzungB[0]();
        gelaufen.Should().Equal("A", "B");
    }

    [Fact]
    public async Task Einreihen_MitKontext_GehtAnDenKontextUndNichtAnDieSitzung()
    {
        var sitzung = new List<Action>();
        await Task.Run(() =>
        {
            OberflaechenTakt.SitzungFuerAblaufSetzen(sitzung.Add);
            using var kontext = new SammelKontext();

            OberflaechenTakt.Einreihen(() => { });

            kontext.Wartend.Should().Be(1);
        });

        sitzung.Should().BeEmpty();
    }
}
