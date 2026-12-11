using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.MiniTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Die Ebenen der Menüs „Simulieren“ und „Zurücksetzen“ im Spielplan (#534), hier am Mini-Turnier: Gruppe,
/// Auswahl und Runde treffen genau ihre Spiele. Die Mengen selbst (Spieltag, Hin-/Rückrunde, Gruppe, Auswahl)
/// prüfen <c>LigaSaisonTests</c> und <c>SimulationsServiceTests</c> als Unit-Test (#773); die Menüeinträge für
/// Spieltag und Hin-/Rückrunde entscheidet <c>SpielmengenAktionen</c> im WinUi-ViewModel, ohne eigenes GUI-Szenario.
/// Geprüft werden Invarianten, keine festen Ergebnisse.</summary>
public sealed class SimulierenVariantenTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    [Fact]
    public void MiniTurnier_GruppeAuswahlUndRunde_TreffenNurIhreSpiele()
    {
        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnenFuer(Aufbauen(app.Aufbau, Stand.GruppenAusgelost));
        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(GRUPPENPHASE);
        var erstes = spielplan.Spiele()[0];

        spielplan.SpielWaehlen(erstes.Heim, erstes.Auswaerts);
        spielplan.Simulieren(Spielmenge.Gruppe, 6);
        var gruppe = GespielteGruppe(spielplan.Spiele(), erstes);

        spielplan.SpielWaehlen(erstes.Heim, erstes.Auswaerts);
        spielplan.Zuruecksetzen(Spielmenge.Gruppe, 6);
        spielplan.Spiele().Should().OnlyContain(s => !s.IstGespielt, "die Gruppe ist zurückgesetzt");

        var andere = spielplan.Spiele().First(s => !gruppe.Contains(s.Heim));
        spielplan.SpieleMarkieren((erstes.Heim, erstes.Auswaerts), (andere.Heim, andere.Auswaerts));
        spielplan.Simulieren(Spielmenge.Auswahl, 2);
        spielplan.Spiele().Where(s => s.IstGespielt).Select(s => (s.Heim, s.Auswaerts)).Should().BeEquivalentTo(
            [(erstes.Heim, erstes.Auswaerts), (andere.Heim, andere.Auswaerts)], "nur die markierten Spiele sind gespielt");

        spielplan.Zuruecksetzen(Spielmenge.Runde, 2);
        spielplan.Spiele().Should().HaveCount(SPIELE_GRUPPENPHASE).And.OnlyContain(s => !s.IstGespielt);
    }

    public void Dispose()
    {
        app.BeiFehlschlagBelegeSichern();
        app.Hauptfenster.Aufraeumen();
    }

    /// <summary>Gespielt sind genau die sechs Spiele einer Vierergruppe (jeder gegen jeden), darunter
    /// <paramref name="gewaehlt"/>. Liefert die Mannschaften der Gruppe.</summary>
    private static HashSet<string> GespielteGruppe(IReadOnlyList<SpielZeile> spiele, SpielZeile gewaehlt)
    {
        var gespielt = spiele.Where(s => s.IstGespielt).ToList();
        HashSet<string> gruppe = [.. gespielt.SelectMany(s => new[] { s.Heim, s.Auswaerts })];
        gruppe.Should().HaveCount(4).And.Contain([gewaehlt.Heim, gewaehlt.Auswaerts]);
        gespielt.Select(s => string.Join("|", new[] { s.Heim, s.Auswaerts }.Order())).Should()
            .OnlyHaveUniqueItems().And.HaveCount(6, "in der Gruppe spielt jeder einmal gegen jeden");
        return gruppe;
    }
}
