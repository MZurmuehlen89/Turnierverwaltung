using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Application.Tabelle;
using Fussballturnierverwaltung.Domain.Entitaeten.Spiele;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Web.Components.Anzeige;
using Microsoft.AspNetCore.Components;
using System.Globalization;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#806 K5/K8: das Verlaufsdiagramm als eigenes SVG. Die Geometrie rechnet der
/// <see cref="VerlaufDiagrammRechner"/>, hier geht es darum, was davon gezeichnet wird.</summary>
public class VerlaufDiagrammTests
{
    private const double BREIT = 800, SCHMAL = 400;
    private const string SVG = "svg";
    private const string GRAU = "polyline.verlauf-grau";
    private const string HERVOR = "polyline.verlauf-hervor";
    private const string PUNKT = "circle.verlauf-punkt";
    private const string SPALTE = "rect.verlauf-spalte";
    private const string NAME = ".verlauf-name";
    private const string STRICH = "line.verlauf-strich";

    [Fact]
    public async Task OhneGemesseneBreite_ZeichnetNochNichts()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var diagramm = kontext.Render<VerlaufDiagramm>(p => p.Add(d => d.Verlauf, Verlauf()));

        diagramm.FindAll(SVG).Should().BeEmpty();
    }

    [Fact]
    public async Task JeMannschaftEineLinie_HervorgehobeneFarbigMitPunktJeSpieltag()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var diagramm = await ZeichnenAsync(kontext, p => p.Add(d => d.Hervorhebungen, [new(2, "Berta", 2)]));

        diagramm.FindAll(GRAU).Select(l => l.GetAttribute("data-mannschaft")).Should().Equal("1", "3", "4");
        var linie = diagramm.Find(HERVOR);
        linie.GetAttribute("data-mannschaft").Should().Be("2");
        linie.ClassList.Should().Contain("verlauf-farbe-2");
        diagramm.FindAll(PUNKT).Should().HaveCount(3).And.OnlyContain(p => p.ClassList.Contains("verlauf-farbe-2"));
    }

    [Fact]
    public async Task Linien_LiegenWieVomRechnerBerechnet()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var diagramm = await ZeichnenAsync(kontext);

        var layout = VerlaufDiagrammRechner.Berechnen(Verlauf(), [], BREIT);
        diagramm.FindAll(GRAU).Select(l => l.GetAttribute("points")).Should().Equal(layout.Linien.Select(linie =>
            string.Join(' ', linie.Punkte.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.X},{p.Y}")))));
    }

    [Fact]
    public async Task Koordinaten_HabenAuchBeiDeutscherKulturEinenPunktAlsDezimaltrenner()
    {
        var vorher = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            await using var kontext = KomponentenUmgebung.Erstellen();

            var diagramm = await ZeichnenAsync(kontext, breite: 801);

            diagramm.Find(GRAU).GetAttribute("points").Should().MatchRegex(@"^\d+(\.\d+)?,\d+(\.\d+)?( \d+(\.\d+)?,\d+(\.\d+)?)*$");
        }
        finally { CultureInfo.CurrentCulture = vorher; }
    }

    [Fact]
    public async Task AusstehendesSpiel_IstEinHohlerPunktMitHinweis()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var diagramm = await ZeichnenAsync(kontext, p => p.Add(d => d.Hervorhebungen, [new(1, "Anton", 1)]));

        var punkte = diagramm.FindAll(PUNKT);
        punkte.Select(p => p.ClassList.Contains("ausstehend")).Should().Equal(false, false, true);
        punkte[2].QuerySelector("title")!.TextContent.Should().StartWith("Anton\n3. Spieltag: Platz 1").And.Contain("ausstehend");
    }

    [Fact]
    public async Task Zonen_ErscheinenAlsBaenderInIhrerFarbe()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var diagramm = await ZeichnenAsync(kontext, p => p.Add(d => d.Zonen,
            [new(null, 1, 2, null, "Aufstieg", ZonenFarbe.Gruen), new(null, 4, 4, null, "Abstieg", ZonenFarbe.Rot)]));

        diagramm.FindAll("rect.verlauf-zone").Select(b => b.ClassList.Single(k => k.StartsWith("zone-")))
            .Should().Equal("zone-gruen", "zone-rot");
    }

    [Fact]
    public async Task GewaehlterSpieltag_IstHinterlegtUndSagtWieManZurueckkommt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var diagramm = await ZeichnenAsync(kontext, p => p.Add(d => d.AusgewaehlterSpieltag, 2));

        var spalten = diagramm.FindAll(SPALTE);
        spalten.Select(s => s.GetAttribute("data-status")).Should().Equal(null, "gewaehlt", null);
        spalten[1].QuerySelector("title")!.TextContent
            .Should().Be("Darunter steht die Tabelle nach dem 2. Spieltag – erneut klicken für den aktuellen Stand");
        spalten[0].QuerySelector("title")!.TextContent.Should().Be("Tabelle nach dem 1. Spieltag zeigen");
    }

    [Fact]
    public async Task Klicks_MeldenMannschaftBzwSpieltag()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var mannschaften = new List<int>();
        var spieltage = new List<int>();
        var diagramm = await ZeichnenAsync(kontext, p => p
            .Add(d => d.Hervorhebungen, [new(1, "Anton", 1)])
            .Add(d => d.MannschaftGeklickt, mannschaften.Add)
            .Add(d => d.SpieltagGeklickt, spieltage.Add));

        await diagramm.AusloesenAsync("polyline.verlauf-treffer[data-mannschaft='3']", e => e.Click());
        await diagramm.AusloesenAsync("polyline.verlauf-treffer[data-mannschaft='1']", e => e.Click());
        await diagramm.AusloesenAsync($"{SPALTE}[data-spieltag='2']", e => e.Click());
        await diagramm.AusloesenAsync(() => diagramm.FindAll(PUNKT)[2], e => e.Click());

        mannschaften.Should().Equal(3, 1);
        spieltage.Should().Equal(2, 3);
    }

    [Fact]
    public async Task Namen_StehenRechtsNurWennDiePlatzIst()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var diagramm = await ZeichnenAsync(kontext, p => p.Add(d => d.Hervorhebungen, [new(1, "Anton", 1), new(3, "Cäsar", 2)]));

        diagramm.FindAll(NAME).Select(n => n.TextContent.Trim()).Should().Equal("Anton", "Cäsar");
        diagramm.FindAll(STRICH).Select(s => s.GetAttribute("class")).Should()
            .Equal("verlauf-strich verlauf-farbe-1", "verlauf-strich verlauf-farbe-2");
        diagramm.Find(SVG).GetAttribute("width").Should().Be("800");

        await diagramm.InvokeAsync(() => diagramm.Instance.BreiteGemessen(SCHMAL));

        diagramm.FindAll(NAME).Should().BeEmpty();
        diagramm.FindAll(STRICH).Should().BeEmpty("ohne Namen gibt es nichts zu verbinden");
        diagramm.Find(SVG).GetAttribute("width").Should().Be("400");
    }

    [Fact]
    public async Task Beschreibung_NenntSpieltageUndHervorgehobeneMitLetztemPlatz()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var diagramm = await ZeichnenAsync(kontext, p => p.Add(d => d.Hervorhebungen, [new(1, "Anton", 1), new(3, "Cäsar", 2)]));

        var svg = diagramm.Find(SVG);
        svg.GetAttribute("role").Should().Be("img");
        svg.GetAttribute("aria-label").Should().Be(
            "Verlauf des Tabellenplatzes über 3 Spieltage. Hervorgehoben: Anton, zuletzt Platz 1; Cäsar, zuletzt Platz 3.");
    }

    private static async Task<IRenderedComponent<VerlaufDiagramm>> ZeichnenAsync(
        BunitContext kontext, Action<ComponentParameterCollectionBuilder<VerlaufDiagramm>>? parameter = null, double breite = BREIT)
    {
        var diagramm = kontext.Render<VerlaufDiagramm>(p =>
        {
            p.Add(d => d.Verlauf, Verlauf());
            parameter?.Invoke(p);
        });
        await diagramm.InvokeAsync(() => diagramm.Instance.BreiteGemessen(breite));
        return diagramm;
    }

    // Vier Mannschaften, drei Spieltage; Anton (Platz 1) hat am 3. Spieltag ein Nachholspiel
    private static TabellenVerlauf Verlauf()
    {
        var namen = new[] { "Anton", "Berta", "Cäsar", "Dora" };
        return new TabellenVerlauf(null, [1, 2, 3], namen.Length,
            [.. namen.Select((name, i) => new MannschaftsVerlauf(
                new Mannschaft { Id = i + 1, Name = name },
                [.. Enumerable.Range(1, 3).Select(tag => new VerlaufPunkt(tag, i + 1, 9 - i, tag,
                    i == 0 && tag == 3 ? [new Spiel { HeimMannschaftId = 1, AuswaertsMannschaftId = 2, Spieltag = 3 }] : []))]))]);
    }
}
