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

        await seite.AusloesenAsync("[data-testid='Ranglisten.Suche']", e => e.Input("FIFA"));

        seite.WaitForAssertion(() => seite.FindAll("[data-testid='Ranglisten.ListeName']").Select(e => e.TextContent)
            .Should().Equal("FIFA-Weltrangliste"));
    }

    // ── Formular und Art (K1, K2) ──────────────────────────

    [Fact]
    public async Task Auswahl_FuelltDasFormular_ArtIstMitEintraegenGesperrt()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, _) = await RendernAsync(kontext);

        await WaehlenAsync(seite, "UEFA");

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ranglisten.Name']").GetAttribute("value")
            .Should().Be("UEFA-Klubkoeffizient"));
        seite.Find("[data-testid='Ranglisten.Datum']").GetAttribute("value").Should().Be("15.12.2026");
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

        await seite.AusloesenAsync("[data-testid='Ranglisten.Art']", e => e.Change("1"));

        // Das Ereignis läuft über den Renderer und ist nicht zwingend schon verarbeitet
        seite.WaitForAssertion(() => vm.Art.Should().Be(RanglistenArt.Laender));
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

    /// <summary>„31.02.“ ist kein Datum: Gespeichert würde sonst still das bisherige.</summary>
    [Fact]
    public async Task UnlesbaresDatum_SperrtSpeichern_BisZumAbbrechen()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await WaehlenAsync(seite, "UEFA");
        await seite.AusloesenAsync("[data-testid='Ranglisten.Quelle']", e => e.Input("uefa.org"));

        await seite.AusloesenAsync("[data-testid='Ranglisten.Datum']", e => e.Change("31.02.2027"));

        seite.WaitForAssertion(() => vm.SpeichernCommand.CanExecute(null).Should().BeFalse());
        await seite.InvokeAsync(() => vm.AbbrechenCommand.Execute(null));
        seite.WaitForAssertion(() => seite.Find("[data-testid='Ranglisten.Datum']").GetAttribute("value")
            .Should().Be("15.12.2026"));
    }

    [Fact]
    public async Task Eingabe_MachtDasFormularUngespeichert()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await WaehlenAsync(seite, "UEFA");
        seite.WaitForElement("[data-testid='Ranglisten.Name']");
        vm.IsDirty.Should().BeFalse();

        await seite.AusloesenAsync("[data-testid='Ranglisten.Name']", e => e.Input("Neuer Name"));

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

        await WaehlenAsync(seite, "UEFA");
        seite.WaitForAssertion(() => vm.Art.Should().Be(RanglistenArt.Mannschaften));
        await WaehlenAsync(seite, "FIFA");
        seite.WaitForAssertion(() => vm.Art.Should().Be(RanglistenArt.Laender));
        seite.Find("[data-testid='Ranglisten.Art']").GetAttribute("value").Should().Be("1");
        await WaehlenAsync(seite, "UEFA");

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
        await WaehlenAsync(seite, "FIFA");
        seite.WaitForElement("[data-testid='Ranglisten.Name']");
        await seite.AusloesenAsync("[data-testid='Ranglisten.Quelle']", e => e.Input("fifa.com/neu"));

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

    // ── Hinzufügen über die Suchbox (K3) ───────────────────

    private const string HINZUFUEGEN = "[data-testid='Ranglisten.Hinzufuegen']";

    [Fact]
    public async Task Hinzufuegen_BietetNurNochNichtEnthalteneMannschaftenAn()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.InvokeAsync(() => vm.NeuCommand.Execute(null));
        seite.WaitForElement(HINZUFUEGEN);

        await seite.InvokeAsync(() => seite.Find(HINZUFUEGEN).Focus());
        // Die Vorschläge lädt das ViewModel nach dem Anlegen: unter Last erst etwas später
        seite.WaitForAssertion(() => Vorschlaege(seite).Should().Equal("Bayern", "Santos"));
        await seite.AusloesenAsync(HINZUFUEGEN, e => e.KeyDown("ArrowDown"));
        await seite.AusloesenAsync(HINZUFUEGEN, e => e.KeyDown("Enter"));

        seite.WaitForAssertion(() => seite.Find("[data-testid='Ranglisten.EintraegeUeberschrift']").TextContent
            .Should().Be("Einträge (1)"));
        vm.Eintragsliste.Eintraege.Select(z => z.Objekt.Name).Should().Equal("Bayern");
        vm.IsDirty.Should().BeTrue();
        await seite.AusloesenAsync(HINZUFUEGEN, e => e.Focus());
        seite.WaitForAssertion(() => Vorschlaege(seite).Should().Equal("Santos"));
    }

    [Fact]
    public async Task Verbandsfilter_SchraenktDieVorschlaegeEin()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.InvokeAsync(() => vm.NeuCommand.Execute(null));
        var filter = seite.WaitForElement("[data-testid='Ranglisten.HinzufuegenVerband']");
        var uefa = filter.QuerySelectorAll("option").First(o => o.TextContent == "UEFA").GetAttribute("value")!;

        await seite.AusloesenAsync("[data-testid='Ranglisten.HinzufuegenVerband']", e => e.Change(uefa));

        await seite.AusloesenAsync(HINZUFUEGEN, e => e.Focus());
        seite.WaitForAssertion(() => Vorschlaege(seite).Should().Equal("Bayern"));
    }

    [Fact]
    public async Task ArtLaender_BietetLaenderAn()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await seite.InvokeAsync(() => vm.NeuCommand.Execute(null));
        await seite.AusloesenAsync("[data-testid='Ranglisten.Art']", e => e.Change("1"));

        seite.WaitForAssertion(() => seite.Find(HINZUFUEGEN).GetAttribute("placeholder").Should().Be("Land hinzufügen …"));
        await seite.AusloesenAsync(HINZUFUEGEN, e => e.Focus());
        seite.WaitForAssertion(() => Vorschlaege(seite).Should().BeEquivalentTo(["Brasilien", "Deutschland"]));
    }

    [Fact]
    public async Task Auswahlwechsel_SchliesstUndLeertDieSuchbox()
    {
        await using var kontext = KomponentenUmgebung.Erstellen();
        var (seite, vm) = await RendernAsync(kontext);
        await WaehlenAsync(seite, "UEFA");
        await seite.AusloesenAsync(HINZUFUEGEN, e => e.Input("san"));
        await seite.AusloesenAsync(HINZUFUEGEN, e => e.Blur()); // im Browser nimmt schon der Klick auf die Liste der Box den Fokus

        await WaehlenAsync(seite, "FIFA");

        seite.WaitForAssertion(() => vm.Ausgewaehltes!.Name.Should().Be("FIFA-Weltrangliste"));
        seite.Find(HINZUFUEGEN).GetAttribute("value").Should().BeNullOrEmpty();
        seite.Find(HINZUFUEGEN).GetAttribute("aria-expanded").Should().Be("false");
    }

    private static IReadOnlyList<string> Vorschlaege(IRenderedComponent<RanglistenSeite> seite) =>
        [.. seite.FindAll("[data-testid='Ranglisten.Hinzufuegen.Vorschlaege'] [role='option']").Select(o => o.TextContent.Trim())];

    // ── Hilfen ─────────────────────────────────────────────

    private static Task WaehlenAsync(IRenderedComponent<RanglistenSeite> seite, string namensteil) =>
        seite.AusloesenAsync(() => seite.FindAll("[data-testid='Ranglisten.Liste'] [role='option']").First(o => o.TextContent.Contains(namensteil)), e => e.Click());

    private static async Task<(IRenderedComponent<RanglistenSeite> Seite, RanglistenViewModel ViewModel)> RendernAsync(
        BunitContext kontext, bool ranglisten = true)
    {
        var ctx = kontext.Services.GetRequiredService<TurnierverwaltungDbContext>();
        var uefa = new Verband { Name = "UEFA", Kurzname = "UEFA" };
        var conmebol = new Verband { Name = "CONMEBOL", Kurzname = "CONMEBOL" };
        var deutschland = new Land { Name = "Deutschland", Kurzname = "D", FifaCode = "GER", Kontinent = Kontinent.Europa, Verband = uefa };
        var brasilien = new Land { Name = "Brasilien", Kurzname = "BRA", FifaCode = "BRA", Kontinent = Kontinent.Suedamerika, Verband = conmebol };
        var bayern = new Mannschaft
        {
            Name = "Bayern", Kurzname = "FCB", Land = deutschland, Mannschaftsart = Mannschaftsart.Verein,
            OffensivRating = 72, MittelfeldRating = 70, DefensivRating = 70, Heimstaerke = 70, Auswaertsstaerke = 65
        };
        ctx.Mannschaften.AddRange(bayern, new Mannschaft
        {
            Name = "Santos", Kurzname = "SAN", Land = brasilien, Mannschaftsart = Mannschaftsart.Verein,
            OffensivRating = 90, MittelfeldRating = 55, DefensivRating = 60, Heimstaerke = 70, Auswaertsstaerke = 65
        });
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
