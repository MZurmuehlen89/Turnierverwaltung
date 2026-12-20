using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#798 K3: die Eintragstabelle der Ranglisten-Seite – Aufbau (Rang, Name, Punkte, Trennband), Markieren,
/// ↑/↓, „Auf Rang“, Entfernen, Ziehen, „In Liste suchen“, Punkte und Hinzufügen hinter der Markierung. Die Logik steht in
/// <c>RanglistenEintraegeViewModelTests</c>, das Markieren in <c>MarkierListeTests</c>; hier zählt die Verdrahtung.</summary>
public class RanglistenEintraegeSeiteTests
{
    private const string TABELLE = "[data-testid='Ranglisten.Eintraege']";

    // ── Aufbau ─────────────────────────────────────────────

    [Fact]
    public async Task Tabelle_ZeigtRangNamePunkteUndDasTrennbandDesAbschnitts()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);

        seite.Find("[data-testid='Ranglisten.SpaltenKopf']").TextContent.Should().Be("Mannschaft");
        Namen(seite).Should().Equal("Spanien", "Frankreich", "England", "Portugal", "Belgien");
        seite.FindAll("[data-testid='Ranglisten.EintragRang']").Select(e => e.TextContent).Should().Equal("1", "2", "3", "4", "5");
        seite.FindAll("[data-testid='Ranglisten.EintragPunkte']").Select(e => e.GetAttribute("value")).First().Should().Be("1800");
        Zeile(seite, "Spanien").QuerySelector(".bild")!.Should().NotBeNull("das Wappen (hier das Ersatzsymbol) ist eine Bild-Komponente");
        // Der erste Abschnitt beginnt bei Platz 1, der zweite hinter Platz 3
        seite.FindAll("[data-testid='Ranglisten.AbschnittBeginn']").Select(e => e.TextContent)
            .Should().Equal("Obere Gruppe · Spielklasse 1", "Untere Gruppe · Spielklasse 2");
    }

    // ── Markieren und Umsortieren ──────────────────────────

    [Fact]
    public async Task Markieren_ZeigtDieAnzahl_UndSchaltetDieWerkzeugeFrei()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);
        seite.Find("[data-testid='Ranglisten.Hoch']").HasAttribute("disabled").Should().BeTrue();
        seite.Find("[data-testid='Ranglisten.Entfernen']").HasAttribute("disabled").Should().BeTrue();

        await seite.AusloesenAsync(() => Zeile(seite, "Frankreich"), e => e.Click());
        await seite.AusloesenAsync(() => Zeile(seite, "Portugal"), e => e.Click(new MouseEventArgs { CtrlKey = true }));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ranglisten.MarkierungText']").TextContent.Should().Be("2 markiert"));
        seite.Find("[data-testid='Ranglisten.Hoch']").HasAttribute("disabled").Should().BeFalse();
        seite.Find("[data-testid='Ranglisten.Entfernen']").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public async Task Runter_VerschiebtDieMarkierten_UndBehaeltDieMarkierung()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.AusloesenAsync(() => Zeile(seite, "Spanien"), e => e.Click());

        await seite.AusloesenAsync("[data-testid='Ranglisten.Runter']:not([disabled])", e => e.Click());

        seite.WaitForAssertion(() => Namen(seite).Should().Equal("Frankreich", "Spanien", "England", "Portugal", "Belgien"));
        Markierte(seite).Should().Equal("Spanien");
        vm.IsDirty.Should().BeTrue();
        seite.FindAll("[data-testid='Ranglisten.EintragRang']").Select(e => e.TextContent).Should().Equal("1", "2", "3", "4", "5");
    }

    [Fact]
    public async Task AufRang_SetztDieMarkiertenAufDenZielrang()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);
        await seite.AusloesenAsync(() => Zeile(seite, "Belgien"), e => e.Click());
        seite.Find("[data-testid='Ranglisten.AufRang']").HasAttribute("disabled").Should().BeTrue("ohne Zielrang");

        await seite.AusloesenAsync("[data-testid='Ranglisten.ZielRang']", e => e.Input("2"));
        await seite.AusloesenAsync("[data-testid='Ranglisten.AufRang']:not([disabled])", e => e.Click());

        seite.WaitForAssertion(() => Namen(seite).Should().Equal("Spanien", "Belgien", "Frankreich", "England", "Portugal"));
        Markierte(seite).Should().Equal("Belgien");
    }

    [Fact]
    public async Task Entfernen_NimmtDieMarkiertenAusDerListe()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.AusloesenAsync(() => Zeile(seite, "Frankreich"), e => e.Click());
        await seite.AusloesenAsync(() => Zeile(seite, "Belgien"), e => e.Click(new MouseEventArgs { CtrlKey = true }));

        await seite.AusloesenAsync("[data-testid='Ranglisten.Entfernen']:not([disabled])", e => e.Click());

        seite.WaitForAssertion(() => Namen(seite).Should().Equal("Spanien", "England", "Portugal"));
        seite.Find("[data-testid='Ranglisten.EintraegeUeberschrift']").TextContent.Should().Be("Einträge (3)");
        seite.FindAll("[data-testid='Ranglisten.MarkierungText']").Should().BeEmpty();
        vm.IsDirty.Should().BeTrue();
    }

    [Fact]
    public async Task Ziehen_LegtDieMarkierteZeileAufDenRangDerZielzeile()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);

        await seite.AusloesenAsync(() => Zeile(seite, "Spanien"), e => e.DragStart());
        await seite.AusloesenAsync(() => Zeile(seite, "Portugal"), e => e.Drop());

        seite.WaitForAssertion(() => Namen(seite).Should().Equal("Frankreich", "England", "Portugal", "Spanien", "Belgien"));
        Markierte(seite).Should().Equal("Spanien");
    }

    // ── Punkte ─────────────────────────────────────────────

    [Fact]
    public async Task Punkte_TippenMachtUngespeichert_UndAendertDieMarkierungNicht()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.AusloesenAsync(() => Zeile(seite, "England"), e => e.Click());
        vm.IsDirty.Should().BeFalse();

        // Dass ein Klick ins Feld nicht bis zur Zeile durchkommt (stopPropagation), kann bUnit nicht auslösen: Playwright prüft es
        await seite.AusloesenAsync(() => Zeile(seite, "Frankreich").QuerySelector("[data-testid='Ranglisten.EintragPunkte']")!, e => e.Input("1234"));

        vm.Eintragsliste.Eintraege.Single(z => z.Name == "Frankreich").PunkteText.Should().Be("1234");
        vm.IsDirty.Should().BeTrue();
        Markierte(seite).Should().Equal("England");
    }

    // ── Suchen ─────────────────────────────────────────────

    [Fact]
    public async Task InListeSuchen_SpringtZumTreffer_EnterZumNaechsten_UndMeldetKeinTreffer()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);

        await seite.AusloesenAsync("[data-testid='Ranglisten.InListeSuchen']", e => e.Input("en")); // Spanien, England, Belgien

        seite.WaitForAssertion(() => Markierte(seite).Should().Equal("Spanien"));
        await seite.AusloesenAsync("[data-testid='Ranglisten.InListeSuchen']", e => e.KeyDown(new KeyboardEventArgs { Key = "Enter" }));
        seite.WaitForAssertion(() => Markierte(seite).Should().Equal("England"));

        await seite.AusloesenAsync("[data-testid='Ranglisten.InListeSuchen']", e => e.Input("Atlantis"));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ranglisten.KeinTreffer']").TextContent.Should().Be("kein Treffer"));
    }

    // ── Hinzufügen hinter der Markierung ───────────────────

    [Fact]
    public async Task Hinzufuegen_FuegtHinterDemMarkiertenEinUndMarkiertDenNeuen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);
        await seite.AusloesenAsync(() => Zeile(seite, "Frankreich"), e => e.Click());

        await seite.AusloesenAsync("[data-testid='Ranglisten.Hinzufuegen']", e => e.Input("Ital"));
        await seite.AusloesenAsync("[data-testid='Ranglisten.Hinzufuegen']", e => e.KeyDown(new KeyboardEventArgs { Key = "Enter" }));

        seite.WaitForAssertion(() => Namen(seite).Should().Equal("Spanien", "Frankreich", "Italien", "England", "Portugal", "Belgien"));
        Markierte(seite).Should().Equal("Italien");
        seite.Find("[data-testid='Ranglisten.EintraegeUeberschrift']").TextContent.Should().Be("Einträge (6)");
    }

    // ── Hilfen ─────────────────────────────────────────────

    private static AngleSharp.Dom.IElement Zeile(IRenderedComponent<RanglistenSeite> seite, string name) =>
        seite.FindAll($"{TABELLE} [role='row']").First(z => z.QuerySelector("[data-testid='Ranglisten.EintragName']")!.TextContent == name);

    private static IReadOnlyList<string> Namen(IRenderedComponent<RanglistenSeite> seite) =>
        [.. seite.FindAll("[data-testid='Ranglisten.EintragName']").Select(e => e.TextContent)];

    private static IReadOnlyList<string> Markierte(IRenderedComponent<RanglistenSeite> seite) =>
        [.. seite.FindAll($"{TABELLE} [role='row'][aria-selected='true'] [data-testid='Ranglisten.EintragName']").Select(e => e.TextContent)];

    private static async Task<(IRenderedComponent<RanglistenSeite> Seite, RanglistenViewModel ViewModel)> RendernAsync(BunitContext kontext)
    {
        var ctx = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        var europa = new Verband { Name = "UEFA", Kurzname = "UEFA" };
        var land = new Land { Name = "Europa", Kurzname = "EU", FifaCode = "EUR", Kontinent = Kontinent.Europa, Verband = europa };
        string[] namen = ["Spanien", "Frankreich", "England", "Portugal", "Belgien", "Italien"];
        var mannschaften = namen.Select(n => new Mannschaft
        {
            Name = n, Kurzname = n[..3].ToUpperInvariant(), Land = land, Mannschaftsart = Mannschaftsart.Nationalmannschaft,
            OffensivRating = 70, MittelfeldRating = 70, DefensivRating = 70, Heimstaerke = 70, Auswaertsstaerke = 65
        }).ToList();
        ctx.Mannschaften.AddRange(mannschaften);
        var rangliste = new Rangliste { Name = "Testliste", Datum = new DateOnly(2026, 12, 1), Quelle = "test", Art = RanglistenArt.Mannschaften };
        for (var i = 0; i < 5; i++)
            rangliste.Eintraege.Add(new RanglistenEintrag { Mannschaft = mannschaften[i], Rang = i + 1, Punkte = 1800 - i * 10 });
        rangliste.Abschnitte.Add(new RanglistenAbschnitt { Name = "Obere Gruppe", Spielklasse = 1, BisPlatz = 3 });
        rangliste.Abschnitte.Add(new RanglistenAbschnitt { Name = "Untere Gruppe", Spielklasse = 2, BisPlatz = 5 });
        ctx.Ranglisten.Add(rangliste);
        await ctx.SaveChangesAsync();

        var vm = kontext.Services.GetRequiredService<RanglistenViewModel>();
        await vm.AktivierenAsync();
        var seite = kontext.Render<RanglistenSeite>(p => p.Add(s => s.ViewModel, vm));
        await seite.AusloesenAsync(() => seite.FindAll("[data-testid='Ranglisten.Liste'] [role='option']")[0], e => e.Click());
        seite.WaitForElement(TABELLE);
        return (seite, vm);
    }
}
