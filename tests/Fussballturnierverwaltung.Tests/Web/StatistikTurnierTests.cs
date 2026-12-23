using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten.Turnierdurchfuehrung;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#806 K3: der Bereich „Turnier“ im Web zeigt, was das ViewModel auch WinUI liefert.</summary>
public class StatistikTurnierTests
{
    private const string KACHEL = "[data-testid='Statistik.Kachel']";
    private const string BLOCK = "[data-testid='Statistik.Block']";
    private const string SPIELLISTE = "[data-testid='Statistik.Spielliste']";
    private const string SPIEL = "[data-testid='Statistik.Spiel']";
    private const string NAME = "[data-testid='Statistik.Mannschaft']";
    private const string MENUE = "[data-testid='Statistik.Menue'] [role='menuitem']";

    [Fact]
    public async Task Turnier_ZeigtKachelnKennzahlenUndSpiellisten()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);

        await WaehlenAsync(reiter, vm);

        var seite = vm.TurnierSeite!;
        reiter.FindAll(KACHEL).Select(k => (k.QuerySelector("dt")!.TextContent, k.QuerySelector("dd")!.TextContent,
                k.GetAttribute("title")))
            .Should().Equal(seite.Kacheln.Select(k => (k.Bezeichnung, k.Wert, k.Erlaeuterung)));
        var bloecke = seite.Verteilungen.Concat(seite.Weitere).ToList();
        reiter.FindAll($"{BLOCK} h3").Select(h => h.TextContent).Should().Equal(bloecke.Select(b => b.Titel));
        reiter.FindAll($"{BLOCK} tbody tr").Select(z => string.Join('|', z.QuerySelectorAll("th, td").Select(c => c.TextContent)))
            .Should().Equal(bloecke.SelectMany(b => b.Kennzahlen).Select(k => $"{k.Bezeichnung}|{k.Wert}|{k.Zusatz}"));
        reiter.FindAll($"{SPIELLISTE} h3").Select(h => h.TextContent).Should().Equal(seite.Spiellisten.Select(l => l.Titel));
        reiter.FindAll(SPIEL).Select(z => string.Join('|',
                z.QuerySelectorAll("[data-feld]").Select(c => c.TextContent.Trim())))
            .Should().Equal(seite.Spiellisten.SelectMany(l => l.Zeilen)
                .Select(z => $"{z.Runde}|{z.Heim.Name}|{z.Ergebnis}|{z.Detail}|{z.Auswaerts.Name}|{z.Wert}"));
        reiter.FindAll($"{SPIELLISTE} .nebentext").Select(h => h.TextContent)
            .Should().Equal(seite.Spiellisten.Where(l => l.HatHinweis).Select(l => l.Hinweis));
    }

    [Fact]
    public async Task Platzierungen_HebenDenSiegerHervor()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var block = new PlatzierungsBlock("Platzierungen",
        [
            new PlatzierungsZeile(1, new Mannschaft { Id = 1, Name = "Erste" }, "Sieger im Finale"),
            new PlatzierungsZeile(2, new Mannschaft { Id = 2, Name = "Zweite" }, "Verlierer im Finale")
        ], null);

        var turnier = kontext.Render<StatistikTurnier>(p => p.Add(t => t.Seite, new TurnierSeite(block, [], [], [], [])));

        turnier.Find("[data-testid='Statistik.Platzierungen'] h3").TextContent.Should().Be("Platzierungen");
        turnier.Find("tr.st-sieger [data-testid='Statistik.Turniersieger']").TextContent.Should().Be("Erste");
        turnier.Find("[data-testid='Statistik.Platzierung']").TextContent.Should().Be("Zweite");
        turnier.FindAll("[data-testid='Statistik.Platzierungen'] tbody tr")
            .Select(z => (z.QuerySelector(".st-rang")!.TextContent, z.QuerySelector(".st-erlaeuterung")!.TextContent))
            .Should().Equal(("1.", "Sieger im Finale"), ("2.", "Verlierer im Finale"));
    }

    [Fact]
    public async Task Platzierungen_SolangeDerSiegerOffenIst_NennenSieDas()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var block = new PlatzierungsBlock("Meister", [], "Noch offen – das Turnier läuft.");

        var turnier = kontext.Render<StatistikTurnier>(p => p.Add(t => t.Seite, new TurnierSeite(block, [], [], [], [])));

        turnier.Find("[data-testid='Statistik.TurnierausgangOffen']").TextContent
            .Should().Be("Noch offen – das Turnier läuft.");
    }

    /// <summary>Wie in WinUI hängt am Namen das Mannschaftsmenü; hier öffnet es auch der Klick.</summary>
    [Fact]
    public async Task KlickAufMannschaft_BietetDasMenue_UndOeffnetIhreSeite()
    {
        await using var kontext = StatistikWebAufbau.Umgebung();
        var (reiter, vm) = await StatistikWebAufbau.ReiterAsync(kontext);
        await WaehlenAsync(reiter, vm);
        var erste = vm.TurnierSeite!.Spiellisten.SelectMany(l => l.Zeilen).First().Heim;

        await reiter.AusloesenAsync($"{SPIEL} button{NAME}", e => e.Click());
        reiter.WaitForAssertion(() => reiter.FindAll(MENUE).Select(e => e.TextContent.Trim())
            .Should().Equal("Alle Spiele des Teams anzeigen", "Statistik anzeigen"));
        await reiter.AusloesenAsync(() => reiter.FindAll(MENUE)[1], e => e.Click());

        reiter.WaitForAssertion(() => vm.Mannschaft.Seite!.Mannschaft.Id.Should().Be(erste.Id));
        vm.IstMannschaftsbereich.Should().BeTrue();
        // Der Name im Turnierbereich ist dann weg: Der Fokus geht auf die Überschrift
        reiter.WaitForAssertion(() => kontext.JSInterop.Invocations
            .Last(i => i.Identifier == "turnierverwaltung.fokussieren").Arguments[0].Should().Be("Statistik.Titel"));
    }

    private static async Task WaehlenAsync(IRenderedComponent<StatistikReiter> reiter, StatistikViewModel vm)
    {
        await reiter.InvokeAsync(() => vm.AusgewaehlteAuswertung =
            vm.Auswertungen.Single(a => a.Art == StatistikAuswertungsart.Turnier));
        reiter.WaitForAssertion(() => reiter.FindAll(KACHEL).Should().NotBeEmpty());
    }
}
