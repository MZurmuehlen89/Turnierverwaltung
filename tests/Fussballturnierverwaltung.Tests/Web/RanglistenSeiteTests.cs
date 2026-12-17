using Bunit;
using FluentAssertions;
using Fussballturnierverwaltung.Domain.Entitaeten.Ranglisten;
using Fussballturnierverwaltung.Domain.Entitaeten.Stammdaten;
using Fussballturnierverwaltung.Domain.Enums;
using Fussballturnierverwaltung.Infrastructure.Persistenz;
using Fussballturnierverwaltung.Praesentation.ViewModels;
using Fussballturnierverwaltung.Web.Components.Seiten;
using Fussballturnierverwaltung.Web.Components.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace Fussballturnierverwaltung.Tests.Web;

/// <summary>#798 K1/K2/K5: Ranglisten im Browser – Zustände (lädt, leer, keine Auswahl, Fehlermeldung), Art und die
/// abhängige Auswahl, die beim Wechsel und Speichern nicht zurückspringt. Die Logik prüft <c>RanglistenViewModelTests</c>.</summary>
public class RanglistenSeiteTests
{
    // ── Zustände ───────────────────────────────────────────

    [Fact]
    public async Task Laedt_ZeigtPlatzhalterzeilenStattListe()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var vm = kontext.Services.GetRequiredService<RanglistenViewModel>();
        vm.IstLadend = true;

        var seite = kontext.Render<RanglistenSeite>(p => p.Add(s => s.ViewModel, vm));

        seite.FindAll(".platzhalter-zeile").Should().NotBeEmpty();
        seite.FindAll("[data-testid='Ranglisten.Liste']").Should().BeEmpty();
    }

    [Fact]
    public async Task Leer_ZeigtHinweisUndKeinFormular()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var (seite, _) = await RendernAsync(kontext, ranglisten: false);

        seite.Find(".hinweis").TextContent.Should().Contain("Noch keine Ranglisten");
        seite.Find("[data-testid='Ranglisten.Formular'] .hinweis").TextContent
            .Should().Be("Rangliste auswählen oder „Neu“ in der Befehlsleiste klicken.");
    }

    [Fact]
    public async Task Liste_ZeigtNameDatumUndAnzahlDerEintraege()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();

        var (seite, _) = await RendernAsync(kontext);

        var zeile = seite.FindAll("[data-testid='Ranglisten.Liste'] [role='option']").First(o => o.TextContent.Contains("UEFA"));
        zeile.TextContent.Should().Contain("15.12.2026").And.Contain("1 Einträge");
        seite.Find("[data-testid='Ranglisten.Anzahl']").TextContent.Should().Contain("2");
    }

    [Fact]
    public async Task Suche_GrenztDieListeEin()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);

        seite.Find("[data-testid='Ranglisten.Suche']").Input("FIFA");

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Ranglisten.ListeName']").Select(e => e.TextContent)
            .Should().Equal("FIFA-Weltrangliste"));
    }

    // ── Formular und Art (K1, K2) ──────────────────────────

    [Fact]
    public async Task Auswahl_FuelltDasFormular_ArtIstMitEintraegenGesperrt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);

        Waehlen(seite, "UEFA");

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ranglisten.Name']").GetAttribute("value")
            .Should().Be("UEFA-Klubkoeffizient"));
        seite.Find("[data-testid='Ranglisten.Datum']").GetAttribute("value").Should().Be("2026-12-15");
        seite.Find("[data-testid='Ranglisten.Quelle']").GetAttribute("value").Should().Be("uefa.com");
        seite.Find("[data-testid='Ranglisten.Art']").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public async Task Neu_MachtDieArtWaehlbar_SolangeDieListeLeerIst()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);

        await seite.InvokeAsync(() => vm.NeuCommand.Execute(null));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ranglisten.Art']").HasAttribute("disabled").Should().BeFalse());
        seite.Find("[data-testid='Ranglisten.Art']").QuerySelectorAll("option").Select(o => o.TextContent)
            .Should().Equal("Mannschaften", "Länder");
    }

    [Fact]
    public async Task Neu_ArtLaenderWaehlen_SetztDieArtImViewModel()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.InvokeAsync(() => vm.NeuCommand.Execute(null));
        seite.WaitForElement("[data-testid='Ranglisten.Art']");

        seite.Find("[data-testid='Ranglisten.Art']").Change("1");

        vm.Art.Should().Be(RanglistenArt.Laender);
        vm.MitLigapyramide.Should().BeFalse();
    }

    [Fact]
    public async Task OhneName_SpeichernMeldetDenFehlerAufDerSeite()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.InvokeAsync(() => vm.NeuCommand.Execute(null));
        seite.WaitForElement("[data-testid='Ranglisten.Name']");

        await seite.InvokeAsync(async () => await vm.SpeichernCommand.ExecuteAsync(null));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ranglisten.Fehlermeldung']").TextContent.Should().NotBeEmpty());
        vm.IsDirty.Should().BeTrue("das Formular bleibt ungespeichert");
    }

    [Fact]
    public async Task Eingabe_MachtDasFormularUngespeichert()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        Waehlen(seite, "UEFA");
        seite.WaitForElement("[data-testid='Ranglisten.Name']");
        vm.IsDirty.Should().BeFalse();

        seite.Find("[data-testid='Ranglisten.Name']").Input("Neuer Name");

        vm.Name.Should().Be("Neuer Name");
        vm.IsDirty.Should().BeTrue();
        vm.SpeichernCommand.CanExecute(null).Should().BeTrue();
    }

    // ── K5: die Auswahl springt nicht zurück ───────────────

    [Fact]
    public async Task Wechsel_AzuBzuA_BehaeltArtUndFormularUngespeichert()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);

        Waehlen(seite, "UEFA");
        seite.WaitForAssertion(() => vm.Art.Should().Be(RanglistenArt.Mannschaften));
        Waehlen(seite, "FIFA");
        seite.WaitForAssertion(() => vm.Art.Should().Be(RanglistenArt.Laender));
        seite.Find("[data-testid='Ranglisten.Art']").GetAttribute("value").Should().Be("1");
        Waehlen(seite, "UEFA");

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ranglisten.Art']").GetAttribute("value").Should().Be("0"));
        vm.Art.Should().Be(RanglistenArt.Mannschaften);
        vm.Ausgewaehltes!.Name.Should().Be("UEFA-Klubkoeffizient");
        vm.IsDirty.Should().BeFalse("ein Auswahlwechsel allein macht das Formular nicht ungespeichert");
    }

    [Fact]
    public async Task Speichern_BehaeltDieAuswahlUndDieArt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        Waehlen(seite, "FIFA");
        seite.WaitForElement("[data-testid='Ranglisten.Name']");
        seite.Find("[data-testid='Ranglisten.Quelle']").Input("fifa.com/neu");

        await seite.InvokeAsync(async () => await vm.SpeichernCommand.ExecuteAsync(null));

        seite.WaitForAssertion(() => vm.IsDirty.Should().BeFalse());
        vm.Ausgewaehltes!.Name.Should().Be("FIFA-Weltrangliste");
        vm.Art.Should().Be(RanglistenArt.Laender);
        seite.Find("[data-testid='Ranglisten.Art']").GetAttribute("value").Should().Be("1");
        seite.Find("[data-testid='Ranglisten.Quelle']").GetAttribute("value").Should().Be("fifa.com/neu");
        seite.FindAll("[data-testid='Ranglisten.Fehlermeldung']").Should().BeEmpty();
    }

    [Fact]
    public void Zuordnung_DasViewModelHatEineWebSeite()
    {
        SeitenZuordnung.Komponente(typeof(RanglistenViewModel)).Should().Be(typeof(RanglistenSeite));
    }

    // ── Hilfen ─────────────────────────────────────────────

    private static void Waehlen(IRenderedComponent<RanglistenSeite> seite, string namensteil) =>
        seite.FindAll("[data-testid='Ranglisten.Liste'] [role='option']").First(o => o.TextContent.Contains(namensteil)).Click();

    private static async Task<(IRenderedComponent<RanglistenSeite> Seite, RanglistenViewModel ViewModel)> RendernAsync(
        BunitContext kontext, bool ranglisten = true)
    {
        var ctx = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        var uefa = new Verband { Name = "UEFA", Kurzname = "UEFA" };
        var deutschland = new Land { Name = "Deutschland", Kurzname = "D", FifaCode = "GER", Kontinent = Kontinent.Europa, Verband = uefa };
        var bayern = new Mannschaft
        {
            Name = "Bayern", Kurzname = "FCB", Land = deutschland, Mannschaftsart = Mannschaftsart.Verein,
            OffensivRating = 72, MittelfeldRating = 70, DefensivRating = 70, Heimstaerke = 70, Auswaertsstaerke = 65
        };
        ctx.Mannschaften.Add(bayern);
        if (ranglisten)
        {
            var klub = new Rangliste
            {
                Name = "UEFA-Klubkoeffizient", Datum = new DateOnly(2026, 12, 15), Quelle = "uefa.com", Art = RanglistenArt.Mannschaften
            };
            klub.Eintraege.Add(new RanglistenEintrag { Mannschaft = bayern, Rang = 1, Punkte = 100 });
            var welt = new Rangliste
            {
                Name = "FIFA-Weltrangliste", Datum = new DateOnly(2026, 11, 1), Quelle = "fifa.com", Art = RanglistenArt.Laender
            };
            welt.LandEintraege.Add(new LandRanglistenEintrag { Land = deutschland, Rang = 1, Punkte = 1800 });
            ctx.Ranglisten.AddRange(klub, welt);
        }
        await ctx.SaveChangesAsync();
        var vm = kontext.Services.GetRequiredService<RanglistenViewModel>();
        await vm.AktivierenAsync();
        return (kontext.Render<RanglistenSeite>(p => p.Add(s => s.ViewModel, vm)), vm);
    }
}
