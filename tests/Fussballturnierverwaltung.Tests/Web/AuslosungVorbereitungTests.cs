using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;
using Microsoft.AspNetCore.Components.Web;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#801 K4, K5, K7: Teilnehmerpool und Lostöpfe im Web. Die Regeln prüfen die ViewModel-Tests, das echte Ziehen
/// Playwright.</summary>
public class AuslosungVorbereitungTests
{
    private const string VERFUEGBAR = "[data-testid='Auslosung.Verfuegbar']";
    private const string TOPF1 = "[data-testid='Auslosung.Topf1']";
    private const string TOPF2 = "[data-testid='Auslosung.Topf2']";
    private const string ZEILE = "[role='row']";
    private const string ZU_TOPF = "[data-testid='Auslosung.ZuTopf']";
    private const string AUS_TOPF = "[data-testid='Auslosung.AusTopf']";
    private const string WEG = "[data-testid='Auslosung.AusTopfZeile']";
    private const string ZUWEISUNG = "[data-testid='Auslosung.Zuweisung']";

    [Fact]
    public async Task MarkierenUndZielKnopf_VerschiebtInTopfUndZurueck()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await GeoeffnetAsync(kontext);
        var namen = Namen(seite, VERFUEGBAR);

        await Klick(seite, $"{VERFUEGBAR} {ZEILE}", 0);
        await seite.InvokeAsync(() => seite.FindAll($"{VERFUEGBAR} {ZEILE}")[1].Click(new MouseEventArgs { CtrlKey = true }));
        seite.FindAll(ZU_TOPF).Select(e => e.TextContent.Trim()).Should().Equal("→ Topf 1", "→ Topf 2");
        await Klick(seite, ZU_TOPF, 1);

        Warten(seite, () => Namen(seite, TOPF2).Should().Equal(namen[0], namen[1]));
        seite.Find(ZUWEISUNG).TextContent.Should().StartWith("2 / 8");
        Namen(seite, VERFUEGBAR).Should().NotContain(namen[0]);

        await Klick(seite, $"{TOPF2} {ZEILE}", 0);
        await Klick(seite, AUS_TOPF, 0);

        Warten(seite, () => Namen(seite, TOPF2).Should().Equal(namen[1]));
    }

    [Fact]
    public async Task Doppelklick_LegtInDenErstenTopf_KreuzNimmtHeraus()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await GeoeffnetAsync(kontext);
        var erster = Namen(seite, VERFUEGBAR)[0];

        await seite.InvokeAsync(() => seite.FindAll($"{VERFUEGBAR} {ZEILE}")[0].DoubleClick());
        Warten(seite, () => Namen(seite, TOPF1).Should().Equal(erster));

        await Klick(seite, WEG, 0);

        Warten(seite, () => Namen(seite, TOPF1).Should().BeEmpty());
        Namen(seite, VERFUEGBAR).Should().Contain(erster);
    }

    [Fact]
    public async Task Ziehen_InEinenTopf_ZwischenToepfen_UndZurueck()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await GeoeffnetAsync(kontext);
        var erster = Namen(seite, VERFUEGBAR)[0];

        await ZiehenAsync(seite, $"{VERFUEGBAR} {ZEILE}", TOPF1);
        Warten(seite, () => Namen(seite, TOPF1).Should().Equal(erster));

        await ZiehenAsync(seite, $"{TOPF1} {ZEILE}", TOPF2);
        Warten(seite, () => Namen(seite, TOPF2).Should().Equal(erster));
        Namen(seite, TOPF1).Should().BeEmpty();

        await ZiehenAsync(seite, $"{TOPF2} {ZEILE}", VERFUEGBAR);
        Warten(seite, () => Namen(seite, VERFUEGBAR).Should().Contain(erster));
        Namen(seite, TOPF2).Should().BeEmpty();
    }

    [Fact]
    public async Task Abgebrochen_ZeigtDieToepfeOhneAktionen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await GeoeffnetAsync(kontext,
            anpassen: (daten, id) => daten.Auslosungen.Single(a => a.Id == id).Status = AuslosungsStatus.Abgebrochen);

        await Klick(seite, $"{VERFUEGBAR} {ZEILE}", 0);
        await seite.InvokeAsync(() => seite.FindAll($"{VERFUEGBAR} {ZEILE}")[0].DoubleClick());

        seite.FindAll(ZU_TOPF).Should().BeEmpty();
        seite.FindAll($"{VERFUEGBAR} {ZEILE}").Should().OnlyContain(z => z.GetAttribute("draggable") == "false");
        seite.FindAll("[data-testid='Auslosung.TopfLeeren']").Should().OnlyContain(k => k.HasAttribute("disabled"));
        Namen(seite, TOPF1).Should().BeEmpty();
        seite.Find(KOPF).TextContent.Should().Contain("Abgebrochen");
        seite.FindAll("[data-testid='Auslosung.Fehler']").Should().BeEmpty();
    }

    [Fact]
    public async Task Teilnehmerpool_GruppiertNachLand_TauschAendertQuotenUndReiter()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var seite = await GeoeffnetAsync(kontext, quote: true);
        await Klick(seite, "[data-testid='Auslosung.ReiterTeilnehmerpool']", 0);
        const string POOL = "[data-testid='Teilnehmerpool.Pool']";
        Warten(seite, () => seite.FindAll($"{POOL} {ZEILE}").Should().HaveCount(8));
        seite.FindAll("[data-testid='Teilnehmerpool.Gruppe']").Should().HaveCount(2);
        seite.FindAll("[data-testid='Auslosung.PoolHinweis']").Should().BeEmpty();

        await seite.InvokeAsync(() => seite.FindAll($"{POOL} {ZEILE}")[0].DoubleClick());

        Warten(seite, () => seite.FindAll($"{POOL} {ZEILE}").Should().HaveCount(7));
        seite.Find("[data-testid='Auslosung.ReiterTeilnehmerpool']").TextContent.Should().Contain("Quoten offen");
        seite.FindAll("[data-testid='Auslosung.PoolHinweis']").Should().ContainSingle();
        seite.Markup.Should().Contain("Änderungen am Teilnehmerpool sind erst gespeichert");

        await Klick(seite, "[data-testid='Teilnehmerpool.Weitere'] [role='row']", 0);
        await Klick(seite, "[data-testid='Teilnehmerpool.Aufnehmen']", 0);

        Warten(seite, () => seite.FindAll($"{POOL} {ZEILE}").Should().HaveCount(8));
    }

    private const string KOPF = "[data-testid='Auslosung.Kopfzeile']";

    private static async Task<IRenderedComponent<TurnierdurchfuehrungSeite>> GeoeffnetAsync(
        BunitContext kontext, bool quote = false, Action<TurnierverwaltungDbContext, int>? anpassen = null)
    {
        var (seite, _) = await AuslosungWebAufbau.SeiteAsync(kontext, Auslosungsart.NachToepfen, quote, anpassen);
        await AuslosungWebAufbau.OeffnenAsync(seite);
        return seite;
    }

    private static IReadOnlyList<string> Namen(IRenderedComponent<TurnierdurchfuehrungSeite> seite, string liste) =>
        [.. seite.FindAll($"{liste} [data-testid='Auslosung.TeilnehmerName']").Select(e => e.TextContent.Trim())];

    private static Task Klick(IRenderedComponent<TurnierdurchfuehrungSeite> seite, string selektor, int nummer) =>
        seite.InvokeAsync(() => seite.FindAll(selektor)[nummer].Click());

    // Wie der Browser: Zug beginnt an der ersten Zeile, wird auf der Zielliste abgelegt und endet
    private static async Task ZiehenAsync(IRenderedComponent<TurnierdurchfuehrungSeite> seite, string zeile, string ziel)
    {
        await seite.InvokeAsync(() => seite.FindAll(zeile)[0].DragStart());
        await seite.InvokeAsync(() => seite.Find(ziel).Drop());
    }

    private static void Warten(IRenderedComponent<TurnierdurchfuehrungSeite> seite, Action pruefung) =>
        seite.WaitForAssertion(pruefung, TimeSpan.FromSeconds(10));
}
