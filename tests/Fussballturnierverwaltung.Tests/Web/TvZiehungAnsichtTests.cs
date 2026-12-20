using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Tests.Praesentation;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#802 K4: die TV-Ziehung im Web je Rundenform, manuell Schritt für Schritt. Was wann erscheint, bestimmen
/// <c>GruppenKoZiehungsAblauf</c> und seine Tests; hier zählt, dass die Ansicht jeden Schritt zeichnet.</summary>
public class TvZiehungAnsichtTests
{
    private const string ANZEIGE = "[data-testid='Ziehung.Anzeige']";
    private const string FORTSCHRITT = "[data-testid='Ziehung.Fortschritt']";
    private const string ZIEL = "[data-testid='Ziehung.BannerZiel']";
    private const string KACHEL = "[data-testid='Ziehung.GruppenKachel']";
    private const string ZWISCHENSTAND = "[data-testid='Ziehung.Gruppe'], [data-testid='Ziehung.Paarung']";
    private static readonly TimeSpan _frist = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Gruppenphase_ZeigtZielgruppeNeuenPlatzUndZwischenstand_DanachDasErgebnis()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await GestartetAsync(kontext, AuslosungWebAufbau.VierGruppen);
        seite.FindAll(KACHEL).Should().HaveCount(4);
        var gesehen = new Gesehen();

        await BisZumEndeAsync(seite, vm.AuslosungTab.Ziehung, gesehen);

        gesehen.Ziel.Should().BeTrue("das Banner nennt die Zielgruppe");
        gesehen.ZielKachel.Should().BeTrue("die Leiste hebt die Zielgruppe hervor");
        gesehen.NeuerPlatz.Should().BeTrue("der gerade befüllte Platz ist hervorgehoben");
        gesehen.Zwischenstand.Should().BeTrue("nach jedem Topf erscheint der Zwischenstand");
        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Ziehung.ErgebnisGruppe']").Should().HaveCount(4), _frist);
    }

    [Fact]
    public async Task Liga_HatNurEineGruppe_OhneLeisteUndOhneZielSchritt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await GestartetAsync(kontext, AuslosungWebAufbau.Liga);
        var gesehen = new Gesehen();

        await BisZumEndeAsync(seite, vm.AuslosungTab.Ziehung, gesehen);

        gesehen.Kacheln.Should().BeFalse("eine Liga hat nur eine Gruppe");
        gesehen.Ziel.Should().BeFalse("der Schritt „Ziel“ entfällt");
        gesehen.NeuerPlatz.Should().BeTrue();
    }

    [Fact]
    public async Task Paarungen_MitFreilos_ZeigenDiePaarungImFokusUndDasFreilos()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await GestartetAsync(kontext, AuslosungWebAufbau.SchweizerSystemMitFreilos, sieben: true);
        var gesehen = new Gesehen();

        await BisZumEndeAsync(seite, vm.AuslosungTab.Ziehung, gesehen);

        gesehen.FokusPaarung.Should().BeTrue();
        gesehen.Freilos.Should().BeTrue("ein Team der sieben bekommt das Freilos");
        gesehen.Topf.Should().BeTrue("unter der Paarung stehen die Lostöpfe");
    }

    [Fact]
    public async Task RestSofort_BeendetDieAnzeige_UndZeigtDasErgebnis()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await GestartetAsync(kontext, AuslosungWebAufbau.VierGruppen);
        var ziehung = vm.AuslosungTab.Ziehung;
        await WeiterAsync(seite, ziehung);

        await seite.InvokeAsync(() => ziehung.AnimationUeberspringenCommand.Execute(null));

        seite.WaitForAssertion(() => seite.FindAll(ANZEIGE).Should().BeEmpty(), _frist);
        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Ziehung.ErgebnisTeam']").Should().HaveCount(8), _frist);
    }

    /// <summary>Ligaphase: Zellen und Banner-Gegner liegen unter Records, die der Beobachter nicht erreicht. Jedes
    /// Aufdecken muss trotzdem zeichnen. Was wann aufgedeckt wird, prüfen die Tests des Ablaufs.</summary>
    [Fact]
    public async Task Ligaphase_ZeichnetJedesAufdecken_InMatrixUndBanner()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var gegner = new GegnerMatrixZelle { Schluessel = "2", Name = "Zweiter FC", Kurzname = "ZFC", Seite = "Heim", IstAufgedeckt = false };
        var zeile = new GegnerMatrixZeile { Team = new() { Schluessel = "1", Name = "Erster FC" }, Gegner = [gegner], IstGezogen = false };
        var topf = new GegnerMatrixTopf("Topf 1", [new("Topf 2", "Heim", false)], [zeile], IstKompakt: false);
        var ziehung = new ZiehungViewModel
        {
            AnimationLaeuft = true, AnimationMatrizen = [topf], AnimationFokusMatrix = topf, AnimationFokusKopf = "Topf 1 · 1 im Topf",
        };
        var ansicht = kontext.Render<TvZiehungAnsicht>(p => p.Add(a => a.ViewModel, ziehung));
        ansicht.Find(".matrix-zelle").TextContent.Should().Contain("…");
        ansicht.Find("tr.nicht-gezogen").Should().NotBeNull();

        await ansicht.InvokeAsync(() =>
        {
            zeile.IstGezogen = true;
            zeile.ZeigeGezogenHaken = true;
            ziehung.AnimationBannerGegner = [new AnimationsBannerGegner("Topf 2 · Heim", gegner, IstNeu: true)];
        });
        ansicht.WaitForAssertion(() => ansicht.Find("[data-testid='Ziehung.BannerGegner']").TextContent.Should().Contain("…"), _frist);
        ansicht.FindAll(".haken").Should().ContainSingle();
        ansicht.FindAll("tr.nicht-gezogen").Should().BeEmpty();

        // Erst nach dem Zeichnen des Banners, wie im Ablauf nach der Pause
        await ansicht.InvokeAsync(() => gegner.IstAufgedeckt = true);
        ansicht.WaitForAssertion(() => ansicht.Find("[data-testid='Ziehung.BannerGegner']").TextContent.Should().Contain("ZFC"), _frist);
        ansicht.Find(".matrix-zelle").TextContent.Should().Contain("ZFC");

        await ansicht.InvokeAsync(() => ziehung.AnimationZeigeUebersicht = true);
        ansicht.WaitForAssertion(() => ansicht.FindAll("[data-testid='Ziehung.Zwischenstand'] [data-testid='Ziehung.Matrix']")
            .Should().ContainSingle(), _frist);
        ansicht.FindAll("[data-testid='Ziehung.FokusKopf']").Should().BeEmpty("der Zwischenstand ersetzt den Fokus");
    }

    // ── Aufbau ──────────────────────────────────────────────────────────────────

    /// <summary>Was die Ansicht während der Ziehung mindestens einmal gezeigt hat.</summary>
    private sealed class Gesehen
    {
        public bool Ziel, ZielKachel, Kacheln, NeuerPlatz, Zwischenstand, FokusPaarung, Freilos, Topf;

        public void Erfassen(IRenderedComponent<TurnierdurchfuehrungSeite> seite)
        {
            Ziel |= seite.FindAll(ZIEL).Count > 0;
            Kacheln |= seite.FindAll(KACHEL).Count > 0;
            ZielKachel |= seite.FindAll($"{KACHEL}.ziel").Count > 0;
            NeuerPlatz |= seite.FindAll(".tv-zeile.neu").Count > 0;
            Zwischenstand |= seite.FindAll(ZWISCHENSTAND).Count > 0;
            FokusPaarung |= seite.FindAll("[data-testid='Ziehung.FokusPaarung']").Count > 0;
            Freilos |= seite.FindAll($"{ANZEIGE} .freilos").Count > 0;
            Topf |= seite.FindAll("[data-testid='Ziehung.Topf']").Count > 0;
        }
    }

    /// <summary>Füllt die Töpfe der Auslosung „Nach Töpfen“ und startet sie mit TV-Modus manuell.</summary>
    private static async Task<(IRenderedComponent<TurnierdurchfuehrungSeite>, TurnierdurchfuehrungViewModel)> GestartetAsync(
        BunitContext kontext, Action<TurnierverwaltungDbContext, int> anpassen, bool sieben = false)
    {
        var (seite, vm) = await AuslosungWebAufbau.SeiteAsync(kontext, Auslosungsart.NachToepfen, anpassen: anpassen);
        await AuslosungWebAufbau.OeffnenAsync(seite);
        var auslosung = vm.AuslosungTab;
        await seite.InvokeAsync(async () =>
        {
            await AuslosungTestaufbau.ToepfeFuellenAsync(auslosung);
            if (sieben) await AuslosungWebAufbau.EinTeamHerausnehmenAsync(auslosung);
        });
        // Nicht abwarten: Der Befehl endet erst mit der Ziehung, und die wartet auf „Weiter“
        await seite.InvokeAsync(() => { _ = auslosung.AuslosungMitTvModusManuellAusfuehrenCommand.ExecuteAsync(null); });
        seite.WaitForAssertion(() => seite.FindAll(ANZEIGE).Should().ContainSingle(auslosung.Fehlermeldung), _frist);
        return (seite, vm);
    }

    /// <summary>Klickt „Weiter“, bis die Ziehung endet, und erfasst nach jedem gezeichneten Schritt, was zu sehen ist.</summary>
    private static async Task BisZumEndeAsync(
        IRenderedComponent<TurnierdurchfuehrungSeite> seite, ZiehungViewModel ziehung, Gesehen gesehen)
    {
        for (var schritt = 0; schritt < 200 && ziehung.AnimationLaeuft; schritt++)
            await WeiterAsync(seite, ziehung, gesehen);
        ziehung.AnimationLaeuft.Should().BeFalse("die Ziehung endet nach höchstens 200 Schritten");
        seite.WaitForAssertion(() => seite.FindAll(ANZEIGE).Should().BeEmpty(), _frist);
    }

    /// <summary>Wartet, bis die Ziehung auf „Weiter“ wartet und die Ansicht diesen Schritt zeigt, und klickt dann. Der
    /// Fortschritt allein reicht nicht: Pause und Zwischenstand sind Schritte ohne eigene Nummer.</summary>
    private static async Task WeiterAsync(
        IRenderedComponent<TurnierdurchfuehrungSeite> seite, ZiehungViewModel ziehung, Gesehen? gesehen = null)
    {
        seite.WaitForAssertion(() =>
        {
            if (!ziehung.AnimationLaeuft) return;
            ziehung.AnimationWartetAufWeiter.Should().BeTrue();
            seite.Find(FORTSCHRITT).TextContent.Should().Be(ziehung.AnimationFortschrittText);
            seite.Find(".pille-kopf").TextContent.Should().Be(ziehung.AnimationBannerKopf);
            seite.Find("[data-testid='Ziehung.BannerMannschaft']").TextContent.Should().Be(ziehung.AnimationBannerMannschaft ?? "…");
            (seite.FindAll(ZWISCHENSTAND).Count > 0).Should().Be(ziehung.AnimationZeigeListenUebersicht);
        }, _frist);
        gesehen?.Erfassen(seite);
        await seite.InvokeAsync(() => ziehung.AnimationWeiterCommand.Execute(null));
    }
}
