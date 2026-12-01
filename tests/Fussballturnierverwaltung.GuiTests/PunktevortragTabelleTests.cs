using FluentAssertions;
using Fussballturnierverwaltung.GuiTests.Seiten;
using static Fussballturnierverwaltung.GuiTests.HandTurnier;

namespace Fussballturnierverwaltung.GuiTests;

/// <summary>Spalte „Vortrag“ der Tabelle (#719, Lücke aus #355) an einem kleinen, von Hand aufgebauten Turnier: Vorrunde
/// als Liga mit 4 Teams, danach die Endrunde als Liga mit 2 Teams und „halbiert, aufgerundet“. Der Tooltip ist im
/// UIA-Baum nicht verlässlich lesbar, seinen Text prüfen die Unit-Tests (<c>PunktevortragTests</c>). Eigene Klasse und
/// damit eigene App-Sitzung, siehe <see cref="HandTurnier"/>.</summary>
public sealed class PunktevortragTabelleTests(TurnierverwaltungApp app) : IClassFixture<TurnierverwaltungApp>, IDisposable
{
    private const string VORRUNDE = "Vorrunde";
    private const string ENDRUNDE = "Endrunde";
    private const string HALBIERT = "halbiert, aufgerundet (Belgien)";
    private const string KEIN_WERT = "–";

    [Fact]
    public void Vortrag_VorDerAufloesungOhneWert_DanachHalbiertUndAufgerundet()
    {
        string name = EindeutigerName();
        var turniere = app.Hauptfenster.TurniereOeffnen();
        turniere.Anlegen(name, "2027", 4, REGELWERK);
        var runden = turniere.Runden();
        runden.Anlegen(VORRUNDE, "Liga", 4, 2);
        runden.Anlegen(ENDRUNDE, "Liga", 2, 1);
        runden.Auswaehlen(VORRUNDE);
        runden.Auswaehlen(ENDRUNDE);
        runden.VorschlagTextAbwarten().Should().NotBeEmpty("die Endrunde hat eine Lücke im Eingang");
        runden.VorschlagUebernehmen();
        runden.PunkteuebernahmeSichtbarAbwarten(true).Should().BeTrue("die Endrunde hat genau eine Quellrunde mit Tabelle");
        runden.PunkteuebernahmeWaehlen(HALBIERT);
        runden.PaarungFestVorgeben();
        runden.Speichern();

        var vorbelegung = turniere.Vorbelegung();
        vorbelegung.RundeWaehlen(ENDRUNDE);
        foreach (var platzhalter in vorbelegung.Verfuegbar.ToList())
            vorbelegung.Platzieren(platzhalter);
        vorbelegung.Abschliessen();

        var turnier = app.Hauptfenster.TurnierdurchfuehrungOeffnen();
        var auslosung = turnier.Auslosung();
        auslosung.Anlegen(VORRUNDE);
        auslosung.RanglisteWaehlen(MiniTurnier.RANGLISTE);
        auslosung.ToepfeAutomatischBefuellen();
        auslosung.Durchfuehren();

        var spielplan = turnier.Spielplan();
        spielplan.RundeWaehlen(ENDRUNDE);
        spielplan.Vortraege().Should().OnlyContain(v => v.Vortrag == KEIN_WERT,
            "davor: solange die Teilnehmer der Endrunde nicht feststehen, gibt es keinen Vortragswert");

        spielplan.RundeWaehlen(VORRUNDE);
        spielplan.RundeSimulieren(spielplan.Spiele().Count);
        var punkte = turnier.Statistik().Tabelle("Gesamt").ToDictionary(z => z.Mannschaft, z => z.Zahl("Pkt"));

        spielplan = turnier.Spielplan(); // der Reiter „Statistik“ hat den Spielplan verdrängt
        spielplan.RundeWaehlen(ENDRUNDE);
        var vortraege = spielplan.Vortraege();
        vortraege.Should().HaveCount(2);
        foreach (var (mannschaft, vortrag) in vortraege)
            vortrag.Should().Be(Erwartet(punkte[mannschaft]),
                "der Vortrag von {0} sind seine {1} Punkte aus der Vorrunde, halbiert und aufgerundet", mannschaft, punkte[mannschaft]);
    }

    public void Dispose() => app.BeiFehlschlagBelegeSichern();

    /// <summary>Halbiert und aufgerundet; bei ungerader Punktzahl mit „↑“ (die Anzeige der Spalte).</summary>
    private static string Erwartet(int quellPunkte) => $"{(quellPunkte + 1) / 2}{(quellPunkte % 2 == 1 ? "↑" : "")}";
}
