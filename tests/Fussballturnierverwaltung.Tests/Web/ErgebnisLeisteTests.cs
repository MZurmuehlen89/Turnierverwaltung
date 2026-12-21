using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Regelwerke;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>Die Ergebnisleiste im Web (#803, K2 und K3): welche Zeilen sie je Entscheidungsverfahren zeigt, Speichern,
/// Platzhalter und Escape. Die Regeln selbst prüfen die <c>ErgebnisFormularViewModelTests</c>.</summary>
public class ErgebnisLeisteTests
{
    [Fact]
    public async Task NichtsGewaehlt_ZeigtNurDenHinweis()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SpielplanWebAufbau.SeiteAsync(kontext);

        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ergebnis.Hinweis']"));
        Zeigt(seite, "Ergebnis.HeimTore").Should().BeFalse();
    }

    [Fact]
    public async Task Gruppenspiel_ZeigtPaarungUndNur90Minuten()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SpielplanWebAufbau.SeiteAsync(kontext);
        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);

        await ErstesSpielWaehlenAsync(seite);
        await EingebenAsync(seite, "Ergebnis.HeimTore", "1");
        await EingebenAsync(seite, "Ergebnis.AuswaertsTore", "1");

        seite.Find("[data-testid='Ergebnis.Paarung']").TextContent
            .Should().Be($"{vm.Formular.HeimName} – {vm.Formular.AuswaertsName}");
        Zeigt(seite, "Ergebnis.HeimToreVerlaengerung").Should().BeFalse();
        Zeigt(seite, "Ergebnis.HeimElfmetertore").Should().BeFalse();
        Zeigt(seite, "Ergebnis.LosHeim").Should().BeFalse();
    }

    [Fact]
    public async Task Verlaengerung_DannElfmeterschiessen_ErscheinenNacheinander()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await HalbfinalSpielAsync(kontext, VerfahrenArt.VerlaengerungKlassisch, VerfahrenArt.Elfmeterschiessen);

        await EingebenAsync(seite, "Ergebnis.HeimTore", "1");
        await EingebenAsync(seite, "Ergebnis.AuswaertsTore", "1");
        seite.WaitForAssertion(() => Zeigt(seite, "Ergebnis.HeimToreVerlaengerung").Should().BeTrue());
        Zeigt(seite, "Ergebnis.HeimElfmetertore").Should().BeFalse();

        await EingebenAsync(seite, "Ergebnis.HeimToreVerlaengerung", "2");
        await EingebenAsync(seite, "Ergebnis.AuswaertsToreVerlaengerung", "2");

        seite.WaitForAssertion(() => Zeigt(seite, "Ergebnis.HeimElfmetertore").Should().BeTrue());
    }

    [Fact]
    public async Task SilverGoal_SiegInDerVerlaengerung_ZeigtDenHaken()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await HalbfinalSpielAsync(kontext, VerfahrenArt.SilverGoal, VerfahrenArt.Elfmeterschiessen);

        await EingebenAsync(seite, "Ergebnis.HeimTore", "1");
        await EingebenAsync(seite, "Ergebnis.AuswaertsTore", "1");
        await EingebenAsync(seite, "Ergebnis.HeimToreVerlaengerung", "2");
        await EingebenAsync(seite, "Ergebnis.AuswaertsToreVerlaengerung", "1");

        seite.WaitForAssertion(() => Zeigt(seite, "Ergebnis.SilverGoal").Should().BeTrue());
    }

    [Fact]
    public async Task Losentscheid_StelltBeideMannschaftenZurWahl_UndSperrtBisDahin()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await HalbfinalSpielAsync(kontext, VerfahrenArt.Losentscheid);

        await EingebenAsync(seite, "Ergebnis.HeimTore", "0");
        await EingebenAsync(seite, "Ergebnis.AuswaertsTore", "0");

        seite.WaitForAssertion(() => Zeigt(seite, "Ergebnis.LosAuswaerts").Should().BeTrue());
        Gesperrt(seite).Should().BeTrue("ohne Losgewinner geht Speichern nicht");

        await seite.AusloesenAsync("[data-testid='Ergebnis.LosHeim']", e => e.Change(true));

        seite.WaitForAssertion(() => Gesperrt(seite).Should().BeFalse());
    }

    [Fact]
    public async Task Wiederholungsspiel_ZeigtEigeneZeile_UndNachRemisElfmeter()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await HalbfinalSpielAsync(kontext, VerfahrenArt.Wiederholungsspiel, VerfahrenArt.Elfmeterschiessen);

        await EingebenAsync(seite, "Ergebnis.HeimTore", "1");
        await EingebenAsync(seite, "Ergebnis.AuswaertsTore", "1");
        seite.WaitForAssertion(() => Zeigt(seite, "Ergebnis.HeimToreWiederholung").Should().BeTrue());
        Zeigt(seite, "Ergebnis.HeimElfmetertore").Should().BeFalse();

        await EingebenAsync(seite, "Ergebnis.HeimToreWiederholung", "0");
        await EingebenAsync(seite, "Ergebnis.AuswaertsToreWiederholung", "0");

        seite.WaitForAssertion(() => Zeigt(seite, "Ergebnis.HeimElfmetertore").Should().BeTrue());
    }

    [Fact]
    public async Task GoldenGoal_ZweiToreInDerVerlaengerung_ZeigtDenFehlerUndSperrt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await HalbfinalSpielAsync(kontext, VerfahrenArt.GoldenGoal, VerfahrenArt.Elfmeterschiessen);

        await EingebenAsync(seite, "Ergebnis.HeimTore", "1");
        await EingebenAsync(seite, "Ergebnis.AuswaertsTore", "1");
        await EingebenAsync(seite, "Ergebnis.HeimToreVerlaengerung", "3");
        await EingebenAsync(seite, "Ergebnis.AuswaertsToreVerlaengerung", "1");

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ergebnis.Fehler']").TextContent.Should().Contain("Golden Goal"));
        Gesperrt(seite).Should().BeTrue();
    }

    [Fact]
    public async Task Platzhalter_ZeigtHinweisStattFelder()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await SpielplanWebAufbau.SeiteAsync(kontext, vorbelegt: true);
        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.HALBFINALE);

        await seite.AusloesenAsync(() => seite.FindAll(SpielplanWebAufbau.ZEILEN)[0], e => e.Click());

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ergebnis.Platzhalter']"));
        Zeigt(seite, "Ergebnis.HeimTore").Should().BeFalse();
        Gesperrt(seite).Should().BeTrue();
    }

    [Fact]
    public async Task Speichern_SchreibtDasErgebnis_UndZeigtEsInDerListe()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SpielplanWebAufbau.SeiteAsync(kontext);
        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);
        await ErstesSpielWaehlenAsync(seite);
        var spielId = vm.AusgewaehlteSpiel!.Id;
        Gesperrt(seite).Should().BeTrue("ohne Änderung gibt es nichts zu speichern");

        await EingebenAsync(seite, "Ergebnis.HeimTore", "2");
        await EingebenAsync(seite, "Ergebnis.AuswaertsTore", "1");
        await seite.AusloesenAsync("[data-testid='Ergebnis.Speichern']", e => e.Click());

        seite.WaitForAssertion(
            () => seite.FindAll("[data-testid='Spiel.Ergebnis']")[0].TextContent.Should().Be("2:1"),
            TimeSpan.FromSeconds(10));
        // Die Leiste füllt sich erst neu, wenn das Speichern den DbContext freigegeben hat
        seite.WaitForAssertion(
            () => seite.Find("[data-testid='Ergebnis.HatErgebnis']").TextContent.Should().Contain("bereits ein Ergebnis"),
            TimeSpan.FromSeconds(10));
        using var scope = kontext.Services.CreateScope();
        var daten = scope.ServiceProvider.GetRequiredService<TurnierverwaltungDbContext>();
        var spiel = await daten.Spiele.Include(s => s.Ergebnis)
            .SingleAsync(s => s.Id == spielId, Xunit.TestContext.Current.CancellationToken);
        spiel.Ergebnis!.HeimToreRegulaer.Should().Be(2);
        spiel.Ergebnis.AuswaertsToreRegulaer.Should().Be(1);
    }

    [Fact]
    public async Task EscapeInDerLeiste_HebtDieAuswahlAuf()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SpielplanWebAufbau.SeiteAsync(kontext);
        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);
        await ErstesSpielWaehlenAsync(seite);

        await seite.AusloesenAsync("[data-testid='Ergebnis.HeimTore']", e => e.KeyDown("Escape"));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ergebnis.Hinweis']"), TimeSpan.FromSeconds(10));
        vm.AusgewaehlteSpiel.Should().BeNull();
        seite.FindAll($"{SpielplanWebAufbau.ZEILEN}[aria-selected='true']").Should().BeEmpty();
    }

    [Fact]
    public async Task EscapeInDerListe_HebtDieAuswahlAuf()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await SpielplanWebAufbau.SeiteAsync(kontext);
        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.GRUPPENPHASE);
        await ErstesSpielWaehlenAsync(seite);

        await seite.AusloesenAsync("[data-testid='Spielplan.Spiele']", e => e.KeyDown("Escape"));

        seite.WaitForAssertion(() => vm.AusgewaehlteSpiel.Should().BeNull(), TimeSpan.FromSeconds(10));
        seite.WaitForAssertion(() => seite.FindAll($"{SpielplanWebAufbau.ZEILEN}[aria-selected='true']").Should().BeEmpty());
    }

    // ── Aufbau ────────────────────────────────────────────────────────────────

    /// <summary>Das erste Halbfinale mit zwei Mannschaften und einem Regelwerk aus <paramref name="verfahren"/>.</summary>
    private static async Task<IRenderedComponent<TurnierdurchfuehrungSeite>> HalbfinalSpielAsync(
        BunitContext kontext, params VerfahrenArt[] verfahren)
    {
        var (seite, _) = await SpielplanWebAufbau.SeiteAsync(kontext, vorbelegt: true, daten => Besetzen(daten, verfahren));
        await SpielplanWebAufbau.RundeWaehlenAsync(seite, ViewModelTestdaten.HALBFINALE);
        await ErstesSpielWaehlenAsync(seite);
        return seite;
    }

    private static void Besetzen(TurnierverwaltungDbContext daten, VerfahrenArt[] verfahren)
    {
        var runde = daten.TurnierRunden.Single(r => r.Name == ViewModelTestdaten.HALBFINALE);
        runde.Regelwerk = new Regelwerk
        {
            Name = "Verfahren",
            Entscheidungsverfahren = [.. verfahren.Select((art, i) => new EntscheidungsVerfahren { Reihenfolge = i + 1, VerfahrenArt = art })]
        };
        var teams = daten.Mannschaften.OrderBy(m => m.Id).Take(2).ToList();
        foreach (var spiel in daten.Spiele.Where(s => s.TurnierRundeId == runde.Id).ToList())
        {
            spiel.HeimMannschaft = teams[0];
            spiel.AuswaertsMannschaft = teams[1];
        }
    }

    private static async Task ErstesSpielWaehlenAsync(IRenderedComponent<TurnierdurchfuehrungSeite> seite)
    {
        await seite.AusloesenAsync(() => seite.FindAll(SpielplanWebAufbau.ZEILEN)[0], e => e.Click());
        seite.WaitForAssertion(() => seite.Find("[data-testid='Ergebnis.HeimTore']"), TimeSpan.FromSeconds(10));
    }

    private static Task EingebenAsync(IRenderedComponent<TurnierdurchfuehrungSeite> seite, string kennung, string wert)
    {
        seite.WaitForAssertion(() => seite.Find($"[data-testid='{kennung}']"));
        return seite.AusloesenAsync($"[data-testid='{kennung}']", e => e.Input(wert));
    }

    private static bool Zeigt(IRenderedComponent<TurnierdurchfuehrungSeite> seite, string kennung) =>
        seite.FindAll($"[data-testid='{kennung}']").Count > 0;

    private static bool Gesperrt(IRenderedComponent<TurnierdurchfuehrungSeite> seite) =>
        seite.Find("[data-testid='Ergebnis.Speichern']").GetAttribute("aria-disabled") == "true";
}
