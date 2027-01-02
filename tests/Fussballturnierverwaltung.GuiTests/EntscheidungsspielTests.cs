using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.GuiTests.Seiten;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Entscheidungsspiel bei Gleichstand (#484). Wann es entsteht, wie es die Tabelle ordnet und was der Satz
/// darunter sagt, prüfen Unit- und ViewModel-Tests (<c>EntscheidungsspielAnzeigeTests</c>); hier bleibt die
/// Verdrahtung: Nach dem letzten Spiel steht es in der Spielliste, sein Ergebnis lässt sich eintragen, und die Tabelle
/// markiert bis dahin die offenen Plätze. Zwei Teams und ein 0:0 genügen: Nach dem Reglement der Serie A entscheidet
/// bei Punktgleichheit um die Meisterschaft ein Spiel.</summary>
public sealed class EntscheidungsspielTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string LIGA = "Liga";
    private const string REGELWERK = "Serie A (Italien)";

    [Fact]
    public void PunktgleicheLiga_SetztEinEntscheidungsspielAn_DessenErgebnisDiePlaetzeVergibt()
    {
        var turnier = TurnierAufbauen();
        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(LIGA);

        spielplan.EinzigesSpielEintragen("1. Spieltag", (0, 0));

        spielplan.Spiele().Select(s => s.Kennung).Should().Equal("ST 1", "Entsch.");
        spielplan.Raenge().Should().Equal("1, Platz offen", "2, Platz offen");
        spielplan.Entscheidungshinweise().Should().ContainSingle().Which.Should().StartWith("Platz 1 und 2 sind offen: ");

        spielplan.EinzigesSpielEintragen("Entscheidungsspiel", (1, 0));

        spielplan.Raenge().Should().Equal("1", "2");
        spielplan.Entscheidungshinweise().Should().ContainSingle().Which.Should()
            .StartWith("Entscheidungsspiel um Platz 1: ").And.Contain("gewinnt 1:0 gegen");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    private TurnierdurchfuehrungSeite TurnierAufbauen()
    {
        string name = HandTurnier.EindeutigerName();
        app.Aufbau.TurnierVonHand(name, 2, REGELWERK, [new(LIGA, Rundenart.Liga, 2, 1, null)], []);
        app.Aufbau.AuslosungDurchfuehren(name, LIGA, Auslosungsart.Zufall, MiniTurnier.RANGLISTE);
        return app.Hauptfenster.TurnierdurchfuehrungOeffnenFuer(name);
    }
}
