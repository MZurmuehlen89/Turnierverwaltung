using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Entitaeten.Turniere;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Die Tabellen neben dem Spielplan im Web (#803, K5): Gruppenkarten, einzelne Gruppe, Rangfolge der Besten,
/// Ligatabelle mit Ansichten, Zonen und Legende, offene Plätze, „Vortrag“ und Buchholz. Die Werte selbst berechnet
/// der <c>TabellenService</c> und prüfen dessen Tests.</summary>
public class SpielplanTabellenTests
{
    private const string GRUPPE = "[data-testid='Tabelle.Gruppe']";
    private const string TEAM = "[data-testid='Tabelle.Mannschaft']";

    [Fact]
    public async Task Gruppenphase_ZeigtBeideGruppenAlsKartenMitLegende()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SpielplanWebAufbau.SeiteAsync(kontext);

        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);

        seite.WaitForAssertion(() => seite.FindAll(GRUPPE).Select(g => g.TextContent.Trim()).Should().Equal("Gruppe A", "Gruppe B"));
        seite.FindAll(TEAM).Should().HaveCount(8);
        seite.Find("[data-testid='Tabelle.Legende']").TextContent.Should().Contain(ViewModelTestdaten.HALBFINALE);
    }

    [Fact]
    public async Task KlickAufEineKarte_ZeigtNurDieseGruppe_UndFiltertDieSpiele()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SpielplanWebAufbau.SeiteAsync(kontext);
        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);
        seite.WaitForAssertion(() => seite.FindAll(GRUPPE).Should().HaveCount(2));

        await seite.AusloesenAsync(() => seite.FindAll(GRUPPE)[1], e => e.Click());

        seite.WaitForAssertion(() => seite.FindAll(GRUPPE).Select(g => g.TextContent.Trim()).Should().Equal("Gruppe B"),
            TimeSpan.FromSeconds(10));
        seite.WaitForAssertion(() => seite.Find("[data-testid='Spielplan.Gruppe']").TextContent.Should().Be("Gruppe B"));
    }

    [Fact]
    public async Task Speichern_AktualisiertDieTabelle()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SpielplanWebAufbau.SeiteAsync(kontext);
        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);
        await seite.AusloesenAsync(() => seite.FindAll(SpielplanWebAufbau.ZEILEN)[0], e => e.Click());
        seite.WaitForAssertion(() => seite.Find("[data-testid='Ergebnis.HeimTore']"), TimeSpan.FromSeconds(10));
        var sieger = vm.Formular.HeimName;

        await seite.AusloesenAsync("[data-testid='Ergebnis.HeimTore']", e => e.Input("2"));
        await seite.AusloesenAsync("[data-testid='Ergebnis.AuswaertsTore']", e => e.Input("0"));
        await seite.AusloesenAsync("[data-testid='Ergebnis.Speichern']", e => e.Click());

        seite.WaitForAssertion(() =>
        {
            var erste = seite.FindAll("[data-testid='Tabelle.Zeile']")[0];
            erste.QuerySelector(TEAM)!.TextContent.Trim().Should().Be(sieger);
            erste.QuerySelector("[data-testid='Tabelle.Punkte']")!.TextContent.Should().Be("3");
        }, TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task BesteGruppendritte_BekommenEineEigeneRangfolge()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SpielplanWebAufbau.SeiteAsync(kontext, anpassen: MitBestenDritten);

        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);

        seite.WaitForAssertion(() => seite.Find("[data-testid='Tabelle.Rangfolge']").TextContent
            .Should().Contain("Platz 3 gruppenübergreifend").And.Contain($"beste 1 → {ViewModelTestdaten.HALBFINALE}"));
    }

    [Theory]
    [InlineData(false, new[] { "Gesamt", "Heim", "Auswärts" })]
    [InlineData(true, new[] { "Gesamt", "Hinrunde", "Rückrunde", "Heim", "Auswärts" })]
    public async Task Liga_ZeigtEineTabelleMitAnsichten(bool mitRueckspiel, string[] ansichten)
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SpielplanWebAufbau.SeiteAsync(kontext, anpassen: daten => AlsLiga(daten, mitRueckspiel));

        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);

        seite.WaitForAssertion(() => seite.FindAll(TEAM).Should().HaveCount(8), TimeSpan.FromSeconds(10));
        seite.FindAll("[data-testid='Tabelle.Ansicht'] [role='radio']").Select(b => b.TextContent.Trim())
            .Should().Equal(ansichten);
    }

    [Fact]
    public async Task SchmaleFenster_SchaltenZwischenSpielenUndTabelle()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SpielplanWebAufbau.SeiteAsync(kontext);
        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);
        seite.WaitForAssertion(() => seite.Find("[data-testid='Spielplan.Ansicht.Tabelle']"));

        await seite.AusloesenAsync("[data-testid='Spielplan.Ansicht.Tabelle']", e => e.Click());

        seite.Find(".spielplan").ClassList.Should().Contain("zeigt-tabelle");
    }

    [Fact]
    public async Task Fortschritt_StehtUeberDemSpielplan()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SpielplanWebAufbau.SeiteAsync(kontext);

        seite.WaitForAssertion(() => seite.Find("[data-testid='Spielplan.Fortschritt']").TextContent
            .Should().Contain("Spiele gespielt"), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Zeilen_MitVortragBuchholzZonenUndOffenenPlaetzen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var eintrag = Eintrag("Team 1");
        eintrag.Rang = 1;
        eintrag.Buchholz = 12;
        eintrag.ZonenFarbe = ZonenFarbe.Gruen;
        eintrag.PunktFarbe = ZonenFarbe.Blau;

        var zeilen = kontext.Render<TabellenZeilen>(p => p
            .Add(z => z.Eintraege, [eintrag])
            .Add(z => z.OffenePlaetze, ["Sieger Quali 6"])
            .Add(z => z.ZeigtBuchholz, true)
            .Add(z => z.ZeigtVortrag, true));

        zeilen.FindAll("th").Select(k => k.TextContent.Trim()).Should().Equal("Platz", "Team", "Sp.", "Tore", "Diff.", "Vortrag", "Pkt.", "BH");
        zeilen.Find("[data-testid='Tabelle.Vortrag']").TextContent.Should().Be("–");
        zeilen.Find("[data-testid='Tabelle.OffenerPlatz']").TextContent.Should().Be("Sieger Quali 6");
        zeilen.Find(".zonen-balken").ClassList.Should().Contain("zone-gruen");
        zeilen.Find(".zonen-punkt").ClassList.Should().Contain("zone-blau");
    }

    [Fact]
    public async Task Zeilen_OhnePunkteuebernahmeUndSchweizerSystem_HabenDieSpaltenNicht()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var zeilen = kontext.Render<TabellenZeilen>(p => p.Add(z => z.Eintraege, [Eintrag("Team 1")]));

        zeilen.FindAll("th").Select(k => k.TextContent.Trim()).Should().Equal("Platz", "Team", "Sp.", "Tore", "Diff.", "Pkt.");
    }

    // ── Aufbau ────────────────────────────────────────────────────────────────

    private static TabellenEintrag Eintrag(string name) => new()
    {
        Mannschaft = new Mannschaft { Name = name }, Spiele = 3, Siege = 2, Unentschieden = 0, Niederlagen = 1,
        Tore = 5, Gegentore = 2, Punkte = 6,
    };

    private static void MitBestenDritten(TurnierverwaltungDbContext daten)
    {
        var quelle = daten.TurnierRunden.Single(r => r.Name == ViewModelTestdaten.GRUPPENPHASE);
        var ziel = daten.TurnierRunden.Single(r => r.Name == ViewModelTestdaten.HALBFINALE);
        daten.Uebergangsregeln.Add(new Uebergangsregel
            { QuellRunde = quelle, ZielRunde = ziel, PlatzierungVon = 3, PlatzierungBis = 3, AnzahlBeste = 1 });
    }

    private static void AlsLiga(TurnierverwaltungDbContext daten, bool mitRueckspiel)
    {
        var runde = daten.TurnierRunden.Single(r => r.Name == ViewModelTestdaten.GRUPPENPHASE);
        runde.Rundenart = Rundenart.Liga;
        runde.GruppenAnzahl = null;
        runde.MitRueckspiel = mitRueckspiel;
    }
}
