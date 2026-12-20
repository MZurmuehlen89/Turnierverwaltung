using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Auslosungen;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#802 K5: die Ziehung von Hand im Web. Wählbar ist nur, was der Schritt anbietet; ein gesperrtes Ziel nennt
/// seinen Grund auch ohne Mauszeiger. Die Ziehungslogik prüfen <c>ManuelleZiehungTests</c>.</summary>
public class HandZiehungAnsichtTests
{
    private const string TEAM = "[data-testid='HandZiehung.Team']";
    private const string GRUPPE = "[data-testid='HandZiehung.Gruppe']";
    private const string PLATZ = "[data-testid='HandZiehung.Platz']";
    private const string ANSAGE = "[data-testid='HandZiehung.Ansage']";
    private const string HINWEIS = "[data-testid='HandZiehung.Hinweis']";
    private const string FORTSCHRITT = "[data-testid='HandZiehung.Fortschritt']";
    private static readonly TimeSpan _frist = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Gruppenphase_BietetNurDenSchrittAn_GesperrteNennenIhrenGrund()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await GestartetAsync(kontext);

        Waehlbare(seite, TEAM).Should().HaveCount(4, "gezogen wird aus Topf 1");
        seite.FindAll(TEAM).Where(t => t.HasAttribute("disabled")).Should().HaveCount(4, "Topf 2 ist noch nicht dran");
        seite.FindAll(GRUPPE).Should().OnlyContain(g => g.HasAttribute("disabled"));

        await WaehlenAsync(seite, TEAM, 0);
        seite.WaitForAssertion(() => seite.Find(ANSAGE).TextContent.Should().Contain("ziehe die Gruppe"), _frist);
        seite.FindAll(TEAM).Should().OnlyContain(t => t.HasAttribute("disabled"));
        await WaehlenAsync(seite, GRUPPE, 0);
        await ZiehenBisGruppenSchrittAsync(seite);

        // Ein gesperrtes Ziel bleibt erreichbar und nennt seinen Grund unter der Ansage
        const string GESPERRT = GRUPPE + "[aria-disabled='true']";
        var grund = seite.Find(GESPERRT).GetAttribute("data-status");
        var fortschritt = seite.Find(FORTSCHRITT).TextContent;
        seite.Find(GESPERRT).HasAttribute("disabled").Should().BeFalse();
        await seite.InvokeAsync(() => seite.Find(GESPERRT).Click());
        seite.WaitForAssertion(() => seite.Find(HINWEIS).TextContent.Should().Be(grund), _frist);
        seite.Find(FORTSCHRITT).TextContent.Should().Be(fortschritt, "ein gesperrtes Ziel zieht nicht");

        await WaehlenAsync(seite, GRUPPE, 0);
        seite.WaitForAssertion(() => seite.FindAll(HINWEIS).Should().BeEmpty("der Grund gilt nur für seinen Schritt"), _frist);

        // Zurücknehmen kommt aus der Befehlsleiste, nicht aus der Ansicht: Sie zeichnet trotzdem neu
        var vorher = seite.Find(ANSAGE).TextContent;
        await seite.InvokeAsync(() => vm.AuslosungTab.HandZiehung.ZuruecknehmenCommand.Execute(null));
        seite.WaitForAssertion(() => seite.Find(ANSAGE).TextContent.Should().NotBe(vorher), _frist);
    }

    [Fact]
    public async Task PositionGelost_BietetDiePlaetzeDerZielgruppeAn()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await GestartetAsync(kontext, (daten, id) =>
            daten.Auslosungen.Single(a => a.Id == id).Gruppenposition = Gruppenposition.AlleGelost);

        await WaehlenAsync(seite, TEAM, 0);
        await WaehlenAsync(seite, GRUPPE, 0);

        seite.WaitForAssertion(() => seite.Find(ANSAGE).TextContent.Should().Contain("ziehe die Position"), _frist);
        seite.FindAll(".hand-karte.ziel").Should().ContainSingle();
        seite.FindAll($".hand-karte.ziel {PLATZ}[data-status='{HandZiehungWahl.STATUS_WAEHLBAR}']").Should().HaveCount(4);
        Waehlbare(seite, PLATZ).Should().HaveCount(4, "nur die Zielgruppe ist dran");

        await WaehlenAsync(seite, PLATZ, 2);

        seite.WaitForAssertion(() => seite.FindAll(".hand-karte.ziel").Should().BeEmpty(), _frist);
        seite.FindAll(PLATZ).Where(p => !p.ClassList.Contains("leer")).Should().ContainSingle()
            .Which.GetAttribute("aria-label").Should().StartWith("Position 3:");
    }

    [Fact]
    public async Task KoRunde_MitFreilos_ZiehtBisZumEndeUndNenntDasFreilos()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await GestartetAsync(kontext, KoRundeMitFreilos, sieben: true);
        seite.FindAll(GRUPPE).Should().BeEmpty("K.-o. zieht Paarungen");
        seite.FindAll("[data-testid='HandZiehung.Paarung']").Should().HaveCount(4);

        for (var zug = 0; zug < 20 && Waehlbare(seite, TEAM).Count > 0; zug++)
            await WaehlenAsync(seite, TEAM, 0);

        vm.AuslosungTab.HandZiehung.IstFertig.Should().BeTrue();
        vm.AuslosungTab.HandZiehungAbschliessenCommand.CanExecute(null).Should().BeTrue();
        seite.WaitForAssertion(() => seite.Find(FORTSCHRITT).TextContent.Should().Be("7 von 7 Teams gezogen"), _frist);
        var paarungen = seite.FindAll("[data-testid='HandZiehung.Paarung']").Select(p => p.TextContent).ToList();
        paarungen.Should().ContainSingle(p => p.Contains("Freilos")).Which.Should().NotContain("vs.");
        paarungen.Should().NotContain(p => p.Contains('…'), "alle Plätze sind besetzt");
    }

    // ── Aufbau ──────────────────────────────────────────────────────────────────

    /// <summary>Öffnet die Auslosung „Manuell“, füllt die Töpfe (je vier Teams, mit <paramref name="sieben"/> drei in
    /// Topf 2) und startet die Ziehung.</summary>
    private static async Task<(IRenderedComponent<TurnierdurchfuehrungSeite>, TurnierdurchfuehrungViewModel)> GestartetAsync(
        BunitContext kontext, Action<TurnierverwaltungDbContext, int>? anpassen = null, bool sieben = false)
    {
        var (seite, vm) = await AuslosungWebAufbau.SeiteAsync(kontext, Auslosungsart.Manuell, anpassen: anpassen);
        await AuslosungWebAufbau.OeffnenAsync(seite);
        var auslosung = vm.AuslosungTab;
        await seite.InvokeAsync(async () =>
        {
            await AuslosungTestaufbau.ToepfeFuellenAsync(auslosung);
            if (sieben)
            {
                var topf2 = auslosung.Arbeitsbereich.Lostoepfe.OrderBy(t => t.Reihenfolge).Last();
                await auslosung.Arbeitsbereich.VerschiebenAsync([topf2.Teilnehmer[0]], topf2.Id, nachTopfId: null);
            }
        });
        await seite.InvokeAsync(() => auslosung.AuslosungAusfuehrenCommand.ExecuteAsync(null));
        seite.WaitForAssertion(() => seite.FindAll(ANSAGE).Should().ContainSingle(auslosung.Fehlermeldung), _frist);
        return (seite, vm);
    }

    private static void KoRundeMitFreilos(TurnierverwaltungDbContext daten, int auslosungId)
    {
        var runde = daten.TurnierRunden.Single(r => r.Name == "Gruppenphase");
        runde.Rundenart = Rundenart.KoRunde;
        runde.GruppenAnzahl = null;
        runde.AusgangsMannschaftsanzahl = 4;
        daten.Add(new AuslosungsRegel { AuslosungId = auslosungId, Regelart = AuslosungsRegelArt.FreilosMoeglich, IstAktiv = true });
    }

    /// <summary>Zieht Teams in ihre Gruppen, bis ein Gruppen-Schritt eine gesperrte Gruppe hat.</summary>
    private static async Task ZiehenBisGruppenSchrittAsync(IRenderedComponent<TurnierdurchfuehrungSeite> seite)
    {
        for (var zug = 0; zug < 20; zug++)
        {
            await WaehlenAsync(seite, TEAM, 0);
            if (seite.FindAll(GRUPPE).Any(g => g.GetAttribute("aria-disabled") == "true")) return;
            await WaehlenAsync(seite, GRUPPE, 0);
        }
        throw new InvalidOperationException("Kein Gruppen-Schritt mit gesperrter Gruppe.");
    }

    private static IReadOnlyList<IElement> Waehlbare(IRenderedComponent<TurnierdurchfuehrungSeite> seite, string art) =>
        seite.FindAll($"{art}[data-status='{HandZiehungWahl.STATUS_WAEHLBAR}']");

    /// <summary>Wartet, bis der Schritt Flächen der Art anbietet, und klickt die mit dem Index. Suchen und Klicken in
    /// einem Renderer-Aufruf: Die Seite zeichnet nach jedem Zug auch über den Beobachter neu.</summary>
    private static async Task WaehlenAsync(IRenderedComponent<TurnierdurchfuehrungSeite> seite, string art, int index)
    {
        seite.WaitForAssertion(() => Waehlbare(seite, art).Count.Should().BeGreaterThan(index), _frist);
        await seite.InvokeAsync(() => Waehlbare(seite, art)[index].Click());
    }
}
