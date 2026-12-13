using FluentAssertions;
using static Fussballturnierverwaltung.GuiTests.MiniTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Gruppen tragen überall Buchstaben und lassen sich im gefilterten Spielplan durchblättern (#544): Kopf der
/// Gruppentabellen und Gruppenleiste zeigen „Gruppe A“, ‹ ist bei der ersten Gruppe gesperrt. Die übrigen Zustände an
/// den Enden prüft <c>SpielplanViewModelTests</c> (#785).</summary>
public sealed class GruppenBlaetternTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    [Fact]
    public void Spielplan_ZeigtBuchstabenUndBlaettertZwischenGruppen_AnDenEndenGesperrt()
    {
        string name = Aufbauen(app.Aufbau, Stand.GruppenAusgelost);
        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnenFuer(name);
        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(GRUPPENPHASE);

        spielplan.GruppenTabellen().Keys.Should().Contain("Gruppe A").And.Contain("Gruppe B");

        spielplan.GruppeFiltern("Gruppe A");
        spielplan.VorigeGruppeMoeglich.Should().BeFalse("vor der ersten Gruppe hört das Blättern auf");

        spielplan.NaechsteGruppe();
        spielplan.GewaehlteGruppe.Should().Be("Gruppe B");

        spielplan.VorigeGruppe();
        spielplan.GewaehlteGruppe.Should().Be("Gruppe A");
    }

    public void Dispose()
    {
        app.BeiFehlschlagBelegeSichern();
        app.Hauptfenster.Aufraeumen();
    }
}
