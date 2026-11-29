using FluentAssertions;
using Fussballturnierverwaltung.Application.Auslosungen;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;

namespace Fussballturnierverwaltung.Tests.Auslosungen;

/// <summary>Wer nach der Topfregel einer Runde vorab in Topf 1 kommt (#577).</summary>
public class Topf1VorgabeTests
{
    private static TurnierRunde Runde(
        Topfregel regel, int? anzahl = null, Rundenart art = Rundenart.Gruppenphase, int[]? gastgeberGruppen = null) =>
        new()
        {
            Rundenart = art, GruppenAnzahl = 8, Topfregel = regel, MeisterTopLaenderAnzahl = anzahl,
            GastgeberGruppen = [.. gastgeberGruppen ?? []]
        };

    private static IReadOnlyList<int> Bestimmen(
        TurnierRunde runde, int[] titelverteidiger, int?[] meister, int[]? teilnehmer = null, int[]? gastgeber = null) =>
        Topf1Vorgabe.Bestimmen(runde, gastgeber ?? [], titelverteidiger, meister, teilnehmer?.ToHashSet());

    // K2
    [Fact]
    public void NachRangliste_TitelverteidigerKommtNichtVorab() =>
        Bestimmen(Runde(Topfregel.NachRangliste), [20], [1, 2]).Should().BeEmpty();

    // K3
    [Fact]
    public void TitelverteidigerUndRangliste_AlleTitelverteidigerVorab() =>
        Bestimmen(Runde(Topfregel.TitelverteidigerUndRangliste), [20, 21], [1, 2]).Should().Equal(20, 21);

    [Fact]
    public void NachRangliste_GastgeberMitFesterGruppeKommtTrotzdemVorab() =>
        Bestimmen(Runde(Topfregel.NachRangliste, gastgeberGruppen: [1]), [20], [], gastgeber: [10]).Should().Equal(10);

    // K4
    [Fact]
    public void MeisterTopLaender_TitelverteidigerUndMeisterDerBestenLaender()
    {
        var runde = Runde(Topfregel.TitelverteidigerUndMeisterTopLaender, anzahl: 3);

        Bestimmen(runde, [20, 21], [1, 2, 3, 4, 5]).Should().Equal(20, 21, 1, 2, 3);
    }

    // K5
    [Fact]
    public void MeisterTopLaender_TitelverteidigerIstSelbstMeister_NaechstesLandRueckt()
    {
        var runde = Runde(Topfregel.TitelverteidigerUndMeisterTopLaender, anzahl: 2);

        // Titelverteidiger 1 ist zugleich Meister des ersten Landes: Meister des dritten Landes rückt nach.
        Bestimmen(runde, [1], [1, 2, 3]).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void MeisterTopLaender_MeisterAusserhalbDesTeilnehmerkreises_NaechstesLandRueckt()
    {
        var runde = Runde(Topfregel.TitelverteidigerUndMeisterTopLaender, anzahl: 2);

        Bestimmen(runde, [], [1, 2, 3], teilnehmer: [2, 3, 4]).Should().Equal(2, 3);
    }

    // K6
    [Fact]
    public void MeisterTopLaender_LandOhneMeister_WirdUebersprungenOhneAusnahme()
    {
        var runde = Runde(Topfregel.TitelverteidigerUndMeisterTopLaender, anzahl: 2);

        Bestimmen(runde, [], [null, 2, null, 4]).Should().Equal(2, 4);
    }

    [Fact]
    public void MeisterTopLaender_LeereTitelverteidigerListeUndKeineMeister_LiefertNichts() =>
        Bestimmen(Runde(Topfregel.TitelverteidigerUndMeisterTopLaender, anzahl: 6), [], []).Should().BeEmpty();

    [Fact]
    public void MeisterTopLaender_OhneAnzahl_NurTitelverteidiger() =>
        Bestimmen(Runde(Topfregel.TitelverteidigerUndMeisterTopLaender), [20], [1, 2]).Should().Equal(20);

    [Fact]
    public void MeisterTopLaender_EinMeisterNurEinmal() =>
        Bestimmen(Runde(Topfregel.TitelverteidigerUndMeisterTopLaender, anzahl: 3), [], [1, 1, 2]).Should().Equal(1, 2);
}
