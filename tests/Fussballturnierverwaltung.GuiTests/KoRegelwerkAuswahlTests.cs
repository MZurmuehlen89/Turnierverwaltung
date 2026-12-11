using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>#624: Das Rundenformular setzt beim Wechsel auf K.-o. ein ungeeignetes Regelwerk zurück (K2) und zeigt dann
/// „— Turnierstandard —“. Was das Formular bei K.-o. anbietet und wann es zurücksetzt, prüft der ViewModel-Test
/// <c>RundenViewModelTests.KoRunde_BietetNurRegelwerkeMitVerfahrenAn_RundenartwechselSetztZurueck</c> (#782); hier bleibt die
/// Verdrahtung der beiden Auswahlfelder. Eigene Klasse und damit eigene App-Sitzung.</summary>
public sealed class KoRegelwerkAuswahlTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string TURNIERSTANDARD = "— Turnierstandard —";
    private const string LIGARUNDE = "Ligarunde";

    [Fact]
    public void KoRunde_RundenartwechselSetztEinRegelwerkOhneVerfahrenZurueck()
    {
        string ohneVerfahren = EindeutigerName();
        string name = EindeutigerName();
        app.Aufbau.RegelwerkOhneVerfahren(ohneVerfahren);
        app.Aufbau.TurnierVonHand(name, 4, REGELWERK, [new(LIGARUNDE, Rundenart.Liga, 4, 2, null)], []);

        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Kopf().Auswaehlen(name);
        var runden = turniere.Runden();
        runden.Auswaehlen(LIGARUNDE);
        runden.RegelwerkWaehlen(ohneVerfahren);
        runden.RegelwerkAbwarten(ohneVerfahren).Should().Be(ohneVerfahren, "davor: eine Liga nimmt auch ein Regelwerk ohne Verfahren");

        runden.RundenartWaehlen("K.o.-Runde");

        runden.RegelwerkAbwarten(TURNIERSTANDARD).Should().Be(TURNIERSTANDARD, "der Turnierstandard hat ein Verfahren");
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();
}
